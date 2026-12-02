using System.Net.Http.Headers;
using System.Net.Http.Json;
using Duo.Api.Helpers;
using Duo.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Duo.Api.Services;

// Daily generic digest, no amounts or bill descriptions outside the authenticated app.
// Claim the date before sending, deliberately at-most-once per day (no blind retries).
public sealed class BillReminderWorker(IServiceScopeFactory scopes,IConfiguration config,
    IHttpClientFactory http,ILogger<BillReminderWorker> log):BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer=new PeriodicTimer(TimeSpan.FromMinutes(15));
        do
        {
            if(!config.GetValue<bool>("Duo:Reminders:Enabled"))continue;
            try
            {
                using var scope=scopes.CreateScope();
                var mail=scope.ServiceProvider.GetRequiredService<AccountEmail>();
                if(!mail.Ready)continue;
                var db=scope.ServiceProvider.GetRequiredService<DuoDbContext>();
                var today=FinanceCalendar.Today;
                // Send after 09:00 Sao Paulo and before midnight. No night-time notifications.
                if(DateTime.UtcNow<FinanceCalendar.ToUtc(today).AddHours(9))continue;
                var horizon=today.AddDays(3);
                var ids=await db.Users.AsNoTracking().Where(u=>u.BillReminderEnabled && u.EmailConfirmed && u.DomainUser.IsActive &&
                    (u.LastReminderAttempt==null || u.LastReminderAttempt<today) &&
                    db.ScheduledBills.Any(b=>b.UserId==u.DomainUserId && !b.Cancelled && b.DueDate>=today && b.DueDate<=horizon &&
                        !db.Transactions.Any(t=>t.UserId==u.DomainUserId && t.ScheduledBillId==b.Id && t.IsConfirmed)))
                    .OrderBy(u=>u.Id).Select(u=>u.Id).Take(50).ToListAsync(stoppingToken);
                foreach(var id in ids)
                {
                    var claimed=await db.Users.Where(u=>u.Id==id && u.BillReminderEnabled && u.EmailConfirmed && u.DomainUser.IsActive &&
                        (u.LastReminderAttempt==null || u.LastReminderAttempt<today))
                        .ExecuteUpdateAsync(x=>x.SetProperty(u=>u.LastReminderAttempt,today),stoppingToken);
                    if(claimed!=1)continue;
                    var email=await db.Users.AsNoTracking().Where(u=>u.Id==id && u.BillReminderEnabled && u.EmailConfirmed && u.DomainUser.IsActive)
                        .Select(u=>u.Email).SingleOrDefaultAsync(stoppingToken);
                    if(string.IsNullOrWhiteSpace(email))continue;
                    using var request=new HttpRequestMessage(HttpMethod.Post,"https://api.resend.com/emails");
                    request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",config["Email:ApiKey"]);
                    request.Headers.TryAddWithoutValidation("Idempotency-Key","duo-reminder-"+id.ToString("N")+"-"+today.ToString("yyyyMMdd"));
                    request.Content=JsonContent.Create(new {from=config["Email:From"],to=new[]{email},
                        subject="DUO — confira seu calendário",
                        text="Voce tem compromissos proximos do vencimento. Acesse "+config["Duo:PublicUrl"]+
                        " e confira Planejamento. Para parar estes lembretes, desative em Minha conta."});
                    try
                    {
                        using var response=await http.CreateClient("BillReminders").SendAsync(request,stoppingToken);
                        if(!response.IsSuccessStatusCode)log.LogWarning("Reminder provider returned HTTP {StatusCode}.",(int)response.StatusCode);
                    }
                    catch(HttpRequestException){log.LogWarning("Reminder provider unavailable.");}
                    catch(OperationCanceledException)when(!stoppingToken.IsCancellationRequested){log.LogWarning("Reminder provider timed out.");}
                }
            }
            catch(Exception ex)when(!stoppingToken.IsCancellationRequested)
            {log.LogWarning("Reminder cycle failed ({ExceptionType}).",ex.GetType().Name);}
        }while(await timer.WaitForNextTickAsync(stoppingToken));
    }
}