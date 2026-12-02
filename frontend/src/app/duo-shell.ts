import { Component, inject, signal } from '@angular/core';
import { CurrencyPipe, DatePipe } from '@angular/common';
import { FormsModule } from '@angular/forms';
import {
  HttpClient,
  HttpHeaders,
  HttpErrorResponse
} from '@angular/common/http';
import { firstValueFrom } from 'rxjs';

interface InsightMonth {
  month: string; income: number; expenses: number; result: number;
  savingsRate: number | null; entryCount: number; isPartial: boolean;
}
interface Insights {
  month: string; currentMonth: string; asOf: string; months: InsightMonth[];
  focus: InsightMonth; previous: InsightMonth | null;
  topCategories: { name: string; amount: number; percentage: number }[];
  achievements: string[]; basis: 'cash';
}
interface Goal {
  id: string; title: string; target: number; dueDate: string | null; archived: boolean;
  updatedAt: string | null; createdAt: string; shared: boolean; owner: boolean; writable: boolean;
  saved: number; ownSaved: number; progress: number;
}
interface GoalEntry {
  id: string; amount: number; withdrawal: boolean; createdAt: string; mine: boolean;
}
interface GoalPage { total: number; page: number; pageSize: number; goals: Goal[]; }
interface ScheduledBill {
  id: string; seriesId: string; occurrence: number; occurrenceCount: number;
  description: string; amount: number; type: number; categoryId: string | null;
  dueDate: string; updatedAt: string | null; status: 'pending' | 'overdue' | 'settled' | 'cancelled';
  settlement: { id: string; walletId: string; transactionDate: string } | null;
}
interface BillCalendarData {
  month: string; today: string; payable: number; receivable: number;
  overduePayable: number; overdueReceivable: number; overdueCount: number; bills: ScheduledBill[];
}
interface AdminAccount {
  userId: string; name: string; email: string | null; emailConfirmed: boolean;
  active: boolean; createdAt: string; lockoutEnd: string | null;
}
interface BudgetRow { id:string; categoryId:string; name:string; limit:number; spent:number; percentage:number; remaining:number; status:string; updatedAt:string|null; }
interface BudgetPage { month:string; categories:{id:string;name:string}[]; budgets:BudgetRow[]; }
interface AlertsPage { today:string; horizon:string; bills:{id:string;description:string;amount:number;dueDate:string;type:number;overdue:boolean}[]; budgets:{id:string;name:string;limit:number;spent:number;status:string}[]; }
interface CashReport { month:string; income:number; expenses:number; result:number; rows:{date:string;description:string;wallet:string;category:string;type:string;amount:number}[]; }
interface SupportTicket { id:string; kind:string; message:string; status:string; reply:string|null; createdAt:string; updatedAt?:string|null; }
interface MembershipStatus {
  kind: 'courtesy' | 'pilot' | 'paid' | 'required';
  courtesy: { startsAt: string; endsAt: string | null } | null;
  checkoutAvailable: boolean; requiresSubscription: boolean; canUse: boolean; syncFailed: boolean;
  subscription: { plan: 'individual' | 'couple'; monthlyCents: number; status: string; paidUntil: string | null;
    owner: boolean; partnerAssigned: boolean; canInvite: boolean; canManage: boolean; canResume: boolean } | null;
}
interface PlanQuotes {
  individualMonthlyCents: number | null; coupleMonthlyCents: number | null;
  savingsCents: number | null; checkoutAvailable: boolean;
}
interface AdminDetails {
  courtesyEnabled: boolean;
  courtesy: { startsAt: string; endsAt: string | null; active: boolean } | null;
  account: AdminAccount & { updatedAt: string | null; accessFailedCount: number; twoFactorEnabled: boolean; hasPassword: boolean };
  maintenanceEnabled: boolean;
  wallets: number; transactions: number; categories: number; loans: number; linked: boolean;
}
interface AdminOverview {
  accounts: number; activeAccounts: number; confirmedAccounts: number; newToday: number;
  linkedCouples: number; wallets: number; transactions: number; loans: number; emailConfigured: boolean;
}
interface AuthResponse {
  userId: string;
  name: string;
  email: string;
  accessToken: string;
  expiresAt: string;
}

interface CardBill {
  month: string;
  dueDate: string;
  amount: number;
  isPaid: boolean;
  paymentId: string | null;
}
interface CreditCard {
  id: string; name: string; creditLimit: number; dueDay: number;
  outstanding: number; available: number; bills: CardBill[];
}
interface CardPurchase {
  id: string; description: string; amount: number; purchaseDate: string; isCancelled: boolean;
  installments: { number: number; billMonth: string; amount: number; isPaid: boolean }[];
}
interface Wallet {
  id: string;
  name: string;
  balance: number;
  color: string;
  type: number;
  initialBalance: number;
  isActive: boolean;
  updatedAt: string | null;
}

interface Transaction {
  id: string;
  description: string;
  amount: number;
  type: number;
  walletName: string;
  transactionDate: string;
}

interface StatementEntry extends Transaction {
  walletId: string;
  categoryId: string | null;
  categoryName: string;
  notes: string | null;
  date: string;
  updatedAt: string | null;
  canEdit: boolean;
  transferGroupId: string | null;
}

interface Statement {
  month: string;
  page: number;
  pageSize: number;
  total: number;
  transactions: StatementEntry[];
}

interface Dashboard {
  month: string;
  totalBalance: number;
  income: number;
  expenses: number;
  monthlyResult: number;
  wallets: Wallet[];
  recentTransactions: Transaction[];
  expensesByCategory: { categoryId: string | null; name: string; amount: number; percentage: number }[];
}

interface PhotoBundle {
  enabled: boolean;
  profile?: string | null;
  cover?: string | null;
  partner?: string | null;
  coupleId?: string | null;
  partnerId?: string | null;
}

interface Couple {
  linkedAt?: string | null;
  coupleId?: string;
  hasCouple: boolean;
  isLinked?: boolean;
  name?: string;
  status: string;
  members?: { userId: string; name: string; isMe: boolean }[];
  privacy?: Privacy;
  pendingInvitation?: { expiresAt: string } | null;
}

interface FinancialSummary {
  name: string;
  balance: number | null;
  income: number | null;
  expenses: number | null;
}

interface CoupleSummary {
  month: string;
  asOf: string;
  own: FinancialSummary;
  partner: FinancialSummary;
}

interface Privacy {
  shareBalance: boolean;
  shareIncome: boolean;
  shareExpenses: boolean;
}

interface Category {
  id: string;
  name: string;
  type: number;
}

interface LoanEvent {
  id: string;
  type: string;
  amount: number;
  description: string;
  eventDate: string;
}

interface LoanItem {
  id: string;
  description: string;
  amount: number;
  outstandingAmount: number;
  isSettled: boolean;
  events: LoanEvent[];
}

interface Loan {
  id: string;
  coupleId: string;
  coupleName: string | null;
  isFormerCouple: boolean;
  coupleEndedAt: string | null;
  updatedAt: string | null;
  description: string;
  status: string;
  isLender: boolean;
  originalAmount: number;
  outstandingAmount: number;
  repaidAmount: number;
  forgivenAmount: number;
  items: LoanItem[];
}

@Component({
  selector: 'app-root',
  standalone: true,
  imports: [FormsModule, CurrencyPipe, DatePipe],
  templateUrl: './duo-shell.html',
  styleUrls: ['./duo-shell.scss', './duo-experience.scss']
})
export class DuoShell {
  private readonly http = inject(HttpClient);
  private accessToken = '';

  email = '';
  password = '';
  registerName = '';
  registering = false;
  accountAction: 'none' | 'forgot' | 'resend' | 'verify' | 'reset' = 'none';
  readonly authOptions = signal<{ registrationAllowed: boolean; emailEnabled: boolean; requiresVerification: boolean } | null>(null);
  private actionToken = '';
  repeatPassword = '';
  profileName = '';
  readonly photos = signal<PhotoBundle | null>(null);
  photoBusy = signal(false);
  photoDraft: { kind: 'profile' | 'couple'; blob: Blob; preview: string; coupleId?: string } | null = null;
  private photoTimer: ReturnType<typeof setTimeout> | undefined;
  currentPassword = '';
  newPassword = '';
  confirmNewPassword = '';
  exportPassword = '';
  tab: 'home' | 'finance' | 'couple' | 'loans' | 'account' | 'insights' | 'cards' | 'goals' | 'bills' | 'plus' | 'admin' | 'planning' | 'reports' | 'support' = 'home';
  readonly adminAvailable = signal(false);
  readonly adminUnlocked = signal(false);
  readonly adminBusy = signal(false);
  readonly adminOverview = signal<AdminOverview | null>(null);
  readonly adminResults = signal<{ total: number; page: number; pageSize: number; users: AdminAccount[] } | null>(null);
  readonly adminDetails = signal<AdminDetails | null>(null);
  adminPassword = '';
  adminCode = '';
  adminQuery = '';
  adminReason = '';
  private adminToken = '';
  private adminGeneration = 0;
  private adminTimer: ReturnType<typeof setTimeout> | undefined;
  readonly reminderPreference=signal<{enabled:boolean;available:boolean}|null>(null);
  setReminders(enabled:boolean):void{
    void this.mutate(()=>firstValueFrom(this.http.put('/api/account/reminders',{enabled},this.authHeaders())),
      enabled?'Lembretes ativados.':'Lembretes desativados.');
  }
  cancelSupport(ticket:SupportTicket):void{
    if(!window.confirm('Cancelar este protocolo?'))return;
    void this.mutate(()=>this.post('account/support/'+ticket.id+'/cancel'),'Solicitação cancelada.');
  }
  eraseIndependentAccount(ticket:SupportTicket):void{
    if(ticket.kind!=='deletion'||ticket.status!=='open')return;
    if(window.prompt('Após revisar retenção e vínculos, digite EXCLUIR para remover definitivamente os dados individuais deste protocolo. Não há desfazer.')!=='EXCLUIR')return;
    void this.adminRead<{message:string}>('support/'+ticket.id+'/erase',{confirmRequestId:ticket.id},result=>{
      this.adminSupport.set([]);this.adminDetails.set(null);this.adminSupportId='';this.adminReply='';this.notice.set(result.message);
    });
  }
  readonly budgetPage=signal<BudgetPage|null>(null);
  readonly planningAlerts=signal<AlertsPage|null>(null);
  readonly cashReport=signal<CashReport|null>(null);
  readonly supportTickets=signal<SupportTicket[]>([]);
  readonly adminSupport=signal<SupportTicket[]>([]);
  readonly adminErasureEnabled=signal(false);
  adminReply='';
  adminSupportId='';
  planningMonth='';
  reportMonth='';
  budgetCategory='';
  budgetLimit:number|null=null;
  supportKind:'support'|'privacy'|'deletion'='support';
  supportMessage='';
  supportPassword='';
  private supportRequestId='';
  private supportFingerprint='';
  get editingBudget():BudgetRow|undefined { return this.budgetPage()?.budgets.find(x=>x.categoryId===this.budgetCategory); }
  chooseBudget():void { this.budgetLimit=this.editingBudget?.limit??null; }
  saveBudget():void {
    if(!this.budgetPage() || !this.budgetCategory || this.budgetLimit===null || this.budgetLimit<=0) return this.invalid('Informe categoria e limite positivo.');
    void this.mutate(()=>firstValueFrom(this.http.put('/api/planning/budgets',{month:this.budgetPage()!.month,categoryId:this.budgetCategory,limit:this.budgetLimit,expectedUpdatedAt:this.editingBudget?.updatedAt??null},this.authHeaders())), 'Orçamento salvo.',()=>{this.budgetCategory='';this.budgetLimit=null;});
  }
  removeBudget(row:BudgetRow):void {
    if(!window.confirm('Remover apenas este limite? Seus lançamentos serão mantidos.'))return;
    const suffix=row.updatedAt?'?expectedUpdatedAt='+encodeURIComponent(row.updatedAt):'';
    void this.mutate(()=>firstValueFrom(this.http.delete('/api/planning/budgets/'+row.id+suffix,this.authHeaders())),'Orçamento removido.',()=>{this.budgetCategory='';this.budgetLimit=null;});
  }
  private async refreshExtras(session:number):Promise<void> {
    if(this.tab==='planning'){
      const [page,alerts]=await Promise.all([firstValueFrom(this.http.get<BudgetPage>('/api/planning/budgets?month='+encodeURIComponent(this.planningMonth),this.authHeaders())),firstValueFrom(this.http.get<AlertsPage>('/api/planning/alerts',this.authHeaders()))]);
      if(session!==this.session)return;
      this.budgetPage.set(page);this.planningMonth=page.month;this.planningAlerts.set(alerts);
    }else if(this.tab==='reports'){
      const data=await firstValueFrom(this.http.get<CashReport>('/api/reports?month='+encodeURIComponent(this.reportMonth),this.authHeaders()));
      if(session!==this.session)return;
      this.cashReport.set(data);this.reportMonth=data.month;
    }else if(this.tab==='account'){
      const data=await firstValueFrom(this.http.get<{enabled:boolean;available:boolean}>('/api/account/reminders',this.authHeaders()));
      if(session===this.session)this.reminderPreference.set(data);
    }else if(this.tab==='support'){
      const data=await firstValueFrom(this.http.get<SupportTicket[]>('/api/account/support',this.authHeaders()));
      if(session!==this.session)return;
      this.supportTickets.set(data);
    }
  }
  async downloadReport():Promise<void>{
    if(this.loading()||!this.cashReport())return;
    if(!window.confirm('Baixar relatório financeiro privado neste dispositivo?'))return;
    const session=this.session;this.loading.set(true);this.error.set('');
    try{
      const month=this.cashReport()!.month;
      const blob=await firstValueFrom(this.http.get('/api/reports/xlsx?month='+encodeURIComponent(month),{...this.authHeaders(),responseType:'blob'}));
      if(session!==this.session)return;
      const url=URL.createObjectURL(blob),a=document.createElement('a');
      a.href=url;a.download='duo-relatorio-'+month+'.xlsx';document.body.appendChild(a);
      try{a.click();}finally{a.remove();setTimeout(()=>URL.revokeObjectURL(url),1000);}
    }catch(e:unknown){if(session===this.session)this.handleFailure(e);}finally{if(session===this.session)this.loading.set(false);}
  }
  printReport():void{
    if(this.tab==='reports'&&this.cashReport()&&!this.loading())window.print();
  }
  sendSupport():void {
    const message=this.supportMessage.trim();
    if(message.length<10||message.length>2000)return this.invalid('Descreva sua solicitação em 10 a 2000 caracteres.');
    if(this.supportKind==='deletion'&&(!this.supportPassword||!window.confirm('Solicitar exclusão? A conta não será apagada agora; o pedido será analisado. Cancele cobranças no portal.')))return;
    const fingerprint=this.supportKind+'|'+message;
    if(!this.supportRequestId||this.supportFingerprint!==fingerprint){this.supportRequestId=crypto.randomUUID();this.supportFingerprint=fingerprint;}
    const body={requestId:this.supportRequestId,kind:this.supportKind,message,password:this.supportKind==='deletion'?this.supportPassword:null};
    this.supportPassword='';
    void this.mutate(()=>this.post('account/support',body),'Solicitação registrada. Acompanhe o protocolo.',()=>{this.supportMessage='';this.supportRequestId='';this.supportFingerprint='';});
  }
  loadAdminSupport():void{
    this.adminSupportId='';this.adminReply='';
    void this.adminRead<{tickets:SupportTicket[];erasureEnabled:boolean}>('support/list',{},data=>{
      this.adminSupport.set(data.tickets);this.adminErasureEnabled.set(data.erasureEnabled);
    });
  }
  replySupport(ticket:SupportTicket):void{
    if(this.adminReply.trim().length<10||!window.confirm('Registrar resposta ao protocolo selecionado?'))return;
    void this.adminRead<{message:string}>('support/'+ticket.id+'/reply',{confirmRequestId:ticket.id,reply:this.adminReply.trim(),expectedUpdatedAt:ticket.updatedAt??null},result=>{
      this.adminSupport.set([]);this.adminSupportId='';this.adminReply='';this.notice.set(result.message);
    });
  }
  readonly membership = signal<MembershipStatus | null>(null);
  readonly planQuotes = signal<PlanQuotes | null>(null);
  courtesyDays = 30;
  courtesyPermanent = false;
  readonly billingBusy = signal(false);
  billingSeatCode = '';
  readonly billingInvite = signal<{ code: string; expiresAt: string } | null>(null);
  async openCheckout(plan: 'individual' | 'couple'): Promise<void> {
    const quote = this.planQuotes();
    const cents = plan === 'couple' ? quote?.coupleMonthlyCents : quote?.individualMonthlyCents;
    if (!quote?.checkoutAvailable || cents == null || this.billingBusy() || this.loading()) return;
    const current = this.membership();
    if (!current || current.kind === 'courtesy' || (current.subscription && !current.subscription.canResume)) return;
    if (!window.confirm('Contratar DUO ' + (plan === 'couple' ? 'Casal' : 'Individual') + ' por ' +
      (cents / 100).toLocaleString('pt-BR', { style: 'currency', currency: 'BRL' }) +
      ' por mês? A assinatura é recorrente. Confira as condições na página de pagamento.')) return;
    await this.billingRedirect('/api/membership/checkout', { plan, expectedMonthlyCents: cents }, 'checkout.stripe.com');
  }
  async openBillingPortal(): Promise<void> {
    await this.billingRedirect('/api/membership/portal', {}, 'billing.stripe.com');
  }
  private async billingRedirect(path: string, body: object, expectedHost: string): Promise<void> {
    if (this.billingBusy() || this.loading()) return;
    const session = this.session;
    this.billingBusy.set(true);
    this.error.set('');
    try {
      const result = await firstValueFrom(this.http.post<{ url: string }>(path, body, this.authHeaders()));
      if (session !== this.session) return;
      const url = new URL(result.url);
      if (url.protocol !== 'https:' || url.hostname !== expectedHost || url.username || url.password || url.port)
        throw new Error('Invalid payment URL');
      window.location.assign(url.href);
    } catch (error: unknown) {
      if (session === this.session) this.handleFailure(error);
    } finally {
      if (session === this.session) this.billingBusy.set(false);
    }
  }
  async inviteBillingSeat(): Promise<void> {
    await this.billingAction('seats/invite', {}, 'Convite de assinatura criado. Compartilhe em privado.', true);
  }
  async acceptBillingSeat(): Promise<void> {
    const code = this.billingSeatCode.trim();
    if (!/^[a-fA-F0-9]{64}$/.test(code)) return this.invalid('Informe o código de 64 caracteres.');
    if (!window.confirm('Aceitar a segunda vaga? Isto vincula somente a assinatura, não seus dados financeiros.')) return;
    await this.billingAction('seats/accept', { code }, 'Vaga vinculada com sucesso.');
  }
  async leaveBillingSeat(): Promise<void> {
    if (!window.confirm('Desvincular a segunda vaga? Isso não cancela a cobrança nem apaga o histórico financeiro.')) return;
    await this.billingAction('seats/leave', {}, 'Vaga desvinculada.');
  }
  private async billingAction(action: string, body: object, message: string, invite = false): Promise<void> {
    if (this.billingBusy() || this.loading()) return;
    const session = this.session;
    this.billingBusy.set(true); this.error.set('');
    try {
      const result = await firstValueFrom(this.http.post<{ code?: string; expiresAt?: string }>('/api/membership/' + action, body, this.authHeaders()));
      if (session !== this.session) return;
      this.billingInvite.set(invite && result?.code && result?.expiresAt ? { code: result.code, expiresAt: result.expiresAt } : null);
      this.billingSeatCode = '';
      await this.refreshMembership(session);
      if (session === this.session) this.notice.set(message);
    } catch (error: unknown) {
      if (session === this.session) this.handleFailure(error);
    } finally {
      if (session === this.session) this.billingBusy.set(false);
    }
  }
  private async refreshMembership(session: number): Promise<void> {
    try {
      const [status, quotes] = await Promise.all([
        firstValueFrom(this.http.get<MembershipStatus>('/api/membership/me', this.authHeaders())),
        firstValueFrom(this.http.get<PlanQuotes>('/api/membership/plans'))
      ]);
      if (session !== this.session) return;
      this.membership.set(status);
      this.planQuotes.set(quotes);
    } catch (error: unknown) {
      if (session !== this.session) return;
      this.membership.set(null);
      this.planQuotes.set(null);
      if (error instanceof HttpErrorResponse && error.status === 401) throw error;
    }
  }
  readonly bills = signal<BillCalendarData | null>(null);
  billsMonth = '';
  billFilter: 'all' | 'pending' | 'settled' | 'overdue' | 'cancelled' = 'all';
  billForm = { description: '', amount: null as number | null, type: 2, categoryId: '', dueDate: '', months: 1 };
  billSettlement: { id: string; walletId: string; date: string } | null = null;
  private billRequestId = '';
  private clearBills(): void {
    this.bills.set(null);
    this.billsMonth = '';
    this.billFilter = 'all';
    this.billForm = { description: '', amount: null, type: 2, categoryId: '', dueDate: '', months: 1 };
    this.billSettlement = null;
    this.billRequestId = '';
  }
  readonly goals = signal<GoalPage | null>(null);
  readonly goalHistory = signal<{ goalId: string; entries: GoalEntry[] } | null>(null);
  goalPage = 1;
  goalForm = { title: '', target: null as number | null, dueDate: '', shared: false };
  goalContribution: { id: string; amount: number | null; withdrawal: boolean } | null = null;
  private goalRequestId = '';
  private contributionRequestId = '';
  private clearGoals(): void {
    this.goals.set(null);
    this.goalHistory.set(null);
    this.goalPage = 1;
    this.goalForm = { title: '', target: null, dueDate: '', shared: false };
    this.goalContribution = null;
    this.goalRequestId = '';
    this.contributionRequestId = '';
  }
  readonly creditCards = signal<CreditCard[]>([]);
  readonly cardPurchases = signal<CardPurchase[]>([]);
  selectedCardId = '';
  cardForm = { name: '', creditLimit: null as number | null, dueDay: 10 };
  purchaseForm = { description: '', amount: null as number | null, installments: 1, purchaseDate: '', firstBillMonth: '' };
  billWalletId = '';
  private cardRequestId = '';
  private purchaseRequestId = '';
  private billRequestIds: Record<string, string> = {};
  get selectedCard(): CreditCard | undefined { return this.creditCards().find(c => c.id === this.selectedCardId); }
  readonly insights = signal<Insights | null>(null);
  readonly insightsMessage = signal('');
  insightsMonth = '';
  readonly achievementCards = [
    { id: 'recorded', icon: '✓', title: 'Começou a organizar', description: 'Pelo menos uma receita ou despesa registrada no período.' },
    { id: 'threeMonths', icon: '✦', title: 'Criando consistência', description: 'Registros em pelo menos três meses do período.' },
    { id: 'positiveMonth', icon: '↗', title: 'Um mês no positivo', description: 'Um mês concluído com receitas maiores que despesas.' },
    { id: 'thousandResult', icon: '★', title: 'Marco de R$ 1.000', description: 'Um mês concluído com resultado de pelo menos R$ 1.000.' }
  ];
  financeView: 'statement' | 'wallets' | 'categories' = 'statement';
  loanView: 'active' | 'pending' | 'history' = 'active';
  loanScope: 'all' | 'current' | 'previous' = 'all';
  private loanDraftCoupleId = '';
  panel: 'wallet' | 'category' | 'transaction' | 'transfer' | 'loan' | '' = '';
  walletForm = { name: '', type: 4, initialBalance: 0 as number | null, color: '#173f35' };
  categoryForm = { name: '', type: 2, icon: 'wallet', color: '#173f35' };
  transactionForm = { walletId: '', categoryId: '', description: '', amount: null as number | null, type: 2, date: '', notes: '' };
  editingEntry: StatementEntry | null = null;
  transferForm = { sourceWalletId: '', destinationWalletId: '', amount: null as number | null, description: '', date: '', notes: '' };
  private transferRequestId = '';
  coupleName = '';
  inviteInput = '';
  readonly invitation = signal<{ token: string; expiresAt: string; coupleId: string } | null>(null);
  privacy: Privacy = { shareBalance: false, shareIncome: false, shareExpenses: false };
  private loanRequestId = '';
  confirmingLoanId = '';
  confirmWalletId = '';
  loanForm = { description: '', notes: '', dueDate: '', sourceWalletId: '', items: [{ description: '', amount: null as number | null }] };
  eventForm: { loanId: string; itemId: string; kind: 'repayment' | 'forgive'; amount: number | null; description: string; limit: number; walletId: string; expectedUpdatedAt: string | null } | null = null;
  readonly allWallets = signal<Wallet[]>([]);
  readonly loanPostings = signal<{ loanId: string; sourceId: string; repayment: boolean; walletId: string; walletName: string; isConfirmed: boolean; updatedAt: string | null; notes: string | null }[]>([]);
  editingWallet: Wallet | null = null;
  adjustmentForm: { wallet: Wallet; actualBalance: number | null; reason: string } | null = null;
  statementWalletId = '';
  postingForm: { loanId: string; sourceId: string; repayment: boolean; walletId: string; amount: number; incoming: boolean; expectedUpdatedAt: string | null } | null = null;
  readonly categories = signal<Category[]>([]);
  readonly statement = signal<Statement | null>(null);
  statementMonth = '';
  readonly notice = signal('');
  readonly needsRefresh = signal(false);
  private expiryTimer: ReturnType<typeof setTimeout> | undefined;
  private session = 0;

  readonly balanceHidden = signal(false);
  readonly userName = signal('');

  // Presentation only: monthly cash-flow ratio; no synthetic financial data.
  cashflowShare(income: number, expenses: number): number {
    const total = income + expenses;
    return total > 0 ? this.chartWidth(income / total * 100) : 0;
  }

  readonly myUserId = signal('');
  toggleBalance(): void {
    this.balanceHidden.update(value => !value);
  }

  get firstName(): string {
    return this.userName().trim().split(/\s+/)[0] || 'você';
  }

  categoryColor(index: number): string {
    return ['#287f65', '#729c81', '#bc8750', '#6482ad', '#a280b6', '#83908a'][index % 6];
  }

  chartWidth(value: number): number {
    return Math.max(0, Math.min(100, Number.isFinite(value) ? value : 0));
  }

  walletLabel(wallet: Wallet): string {
    const name = wallet.name.toLowerCase();
    if (name.includes('nubank')) return 'Nu';
    if (name.includes('inter')) return 'IN';
    if (name.includes('pagbank')) return 'PB';
    if (name.includes('itaú') || name.includes('itau')) return 'IT';
    if (name.includes('bradesco')) return 'BR';
    if (name.includes('santander')) return 'SA';
    if (name.includes('caixa')) return 'CX';
    if (name.includes('sicoob')) return 'SC';
    if (name.includes('picpay')) return 'PP';
    return wallet.name.trim().slice(0, 2).toUpperCase() || 'R$';
  }
  readonly dashboard = signal<Dashboard | null>(null);
  readonly couple = signal<Couple | null>(null);
  readonly coupleSummary = signal<CoupleSummary | null>(null);
  readonly coupleSummaryMessage = signal('');
  private summaryTimer: ReturnType<typeof setTimeout> | undefined;
  private clearCoupleSummary(): void {
    clearTimeout(this.summaryTimer);
    this.coupleSummary.set(null);
    this.coupleSummaryMessage.set('');
  }
  readonly loans = signal<Loan[]>([]);
  readonly loading = signal(false);
  readonly error = signal('');

  constructor() {
    const params = new URLSearchParams(window.location.hash.slice(1));
    const action = params.get('auth');
    if (action === 'verify' || action === 'reset') {
      this.email = params.get('email') ?? '';
      this.actionToken = params.get('token') ?? '';
      this.accountAction = action;
      window.history.replaceState(null, '', window.location.pathname + window.location.search);
    }
    void this.loadAuthOptions();
  }

  reloadAccountOptions(): void { void this.loadAuthOptions(); }

  private async loadAuthOptions(): Promise<void> {
    try {
      this.authOptions.set(await firstValueFrom(this.http.get<{ registrationAllowed: boolean; emailEnabled: boolean; requiresVerification: boolean }>('/api/auth/options')));
    } catch {
      this.authOptions.set(null);
    }
  }

  get authTitle(): string {
    if (this.accountAction === 'forgot') return 'Recuperar senha';
    if (this.accountAction === 'resend') return 'Reenviar confirmação';
    if (this.accountAction === 'verify') return 'Confirmar e-mail';
    if (this.accountAction === 'reset') return 'Criar nova senha';
    return this.registering ? 'Crie sua conta' : 'Bem-vindo ao DUO.';
  }

  openAuthAction(action: typeof this.accountAction): void {
    if (this.loading()) return;
    this.accountAction = action;
    this.registering = false;
    this.actionToken = '';
    this.password = '';
    this.repeatPassword = '';
    this.error.set('');
    this.notice.set('');
  }

  private validNewPassword(value: string): boolean {
    return value.length >= 6 && /\p{L}/u.test(value) && /[0-9]/.test(value);
  }

  async submitAccountAction(): Promise<void> {
    if (this.loading() || this.accountAction === 'none') return;
    const action = this.accountAction;
    const email = this.email.trim();
    if (!email) return this.invalid('Informe seu e-mail.');
    if (action === 'reset' && (!this.validNewPassword(this.password) || this.password !== this.repeatPassword))
      return this.invalid('Use pelo menos 6 caracteres, uma letra e um número, e confirme a nova senha.');
    if ((action === 'reset' || action === 'verify') && !this.actionToken)
      return this.invalid('Abra um link válido recebido por e-mail.');
    this.loading.set(true);
    this.error.set('');
    this.notice.set('');
    try {
      const path = { forgot: 'forgot-password', resend: 'resend-verification', verify: 'verify-email', reset: 'reset-password' }[action];
      const body = action === 'verify' ? { email, token: this.actionToken, password: this.password }
        : action === 'reset' ? { email, token: this.actionToken, newPassword: this.password } : { email };
      await firstValueFrom(this.http.post('/api/auth/' + path, body));
      this.accountAction = 'none';
      this.actionToken = '';
      this.notice.set(action === 'verify' ? 'E-mail confirmado! Entre na sua conta.'
        : action === 'reset' ? 'Senha redefinida! Entre novamente.'
        : 'Se a conta estiver elegível, solicitaremos o envio. Confira o spam. Se o e-mail já foi confirmado, entre ou recupere a senha.');
    } catch (error: unknown) {
      this.error.set(this.message(error));
    } finally {
      this.password = '';
      this.repeatPassword = '';
      this.loading.set(false);
    }
  }

  saveProfile(): void {
    if (this.profileName.trim().length < 2) return this.invalid('Informe um nome válido.');
    void this.mutate(() => firstValueFrom(this.http.put<{ name: string }>('/api/auth/profile',
      { name: this.profileName.trim() }, this.authHeaders())), 'Perfil atualizado.', data => this.userName.set(data.name));
  }

  async changePassword(): Promise<void> {
    if (this.loading()) return;
    if (!this.validNewPassword(this.newPassword) || this.newPassword !== this.confirmNewPassword || !this.currentPassword)
      return this.invalid('Confira a senha atual e a nova senha (mínimo 6 caracteres, uma letra e um número).');
    this.loading.set(true);
    this.error.set('');
    this.notice.set('');
    try {
      await this.post('auth/change-password', { currentPassword: this.currentPassword, newPassword: this.newPassword });
      this.logout();
      this.notice.set('Senha alterada. Entre novamente.');
    } catch (error: unknown) {
      this.handleFailure(error);
    } finally {
      this.currentPassword = '';
      this.newPassword = '';
      this.confirmNewPassword = '';
      this.loading.set(false);
    }
  }

  async exportMyData(): Promise<void> {
    if (this.loading() || !this.exportPassword) return;
    if (!window.confirm('O arquivo contém dados financeiros privados. Deseja baixar uma cópia para este dispositivo?')) return;
    this.loading.set(true);
    this.error.set('');
    this.notice.set('');
    const session = this.session;
    try {
      const archive = await firstValueFrom(this.http.post('/api/account/export', { password: this.exportPassword },
        { ...this.authHeaders(), responseType: 'blob' }));
      if (session !== this.session) return;
      const url = URL.createObjectURL(archive);
      const anchor = document.createElement('a');
      anchor.href = url;
      anchor.download = 'duo-meus-dados-' + new Date().toISOString().slice(0, 10) + '.json';
      document.body.appendChild(anchor);
      try { anchor.click(); }
      finally {
        anchor.remove();
        window.setTimeout(() => URL.revokeObjectURL(url), 1000);
      }
      this.notice.set('Arquivo preparado. Confira os downloads e guarde-o em local seguro.');
    } catch (error: unknown) {
      if (session !== this.session) return;
      if (error instanceof HttpErrorResponse && error.error instanceof Blob && error.status !== 401) {
        try {
          const body = JSON.parse(await error.error.text()) as { message?: string };
          this.error.set(body.message || this.message(error));
        } catch { this.error.set(this.message(error)); }
      } else { this.handleFailure(error); }
    } finally {
      this.exportPassword = '';
      this.loading.set(false);
    }
  }

  monthLabel(month: string, short = false): string {
    const [year, number] = month.split('-');
    const names = ['Janeiro', 'Fevereiro', 'Março', 'Abril', 'Maio', 'Junho',
      'Julho', 'Agosto', 'Setembro', 'Outubro', 'Novembro', 'Dezembro'];
    const name = names[Number(number) - 1];
    return name ? (short ? name.slice(0, 3) + '/' + year.slice(-2) : name + ' de ' + year) : month;
  }

  insightWidth(value: number): number {
    const data = this.insights();
    const max = Math.max(0, ...(data?.months.flatMap(m => [m.income, m.expenses]) ?? []));
    return max > 0 ? this.chartWidth(value / max * 100) : 0;
  }

  private async refreshInsights(session: number): Promise<void> {
    this.insights.set(null);
    this.insightsMessage.set('');
    const month = this.insightsMonth;
    try {
      const result = await firstValueFrom(this.http.get<Insights>('/api/insights' +
        (month ? '?month=' + encodeURIComponent(month) : ''), this.authHeaders()));
      if (session !== this.session || this.tab !== 'insights') return;
      this.insights.set(result);
      this.insightsMonth = result.month;
    } catch (error: unknown) {
      if (session !== this.session || this.tab !== 'insights') return;
      if (error instanceof HttpErrorResponse && error.status === 401) throw error;
      this.insightsMessage.set('Não foi possível carregar sua retrospectiva. Tente atualizar.');
    }
  }

  async shiftInsightsMonth(direction: number): Promise<void> {
    if (this.loading() || this.tab !== 'insights' || ![-1, 1].includes(direction)) return;
    const data = this.insights();
    if (!data) return;
    const [year, month] = data.month.split('-').map(Number);
    const next = year * 12 + month - 1 + direction;
    const value = Math.floor(next / 12) + '-' + String(next % 12 + 1).padStart(2, '0');
    if (value > data.currentMonth || value < '1900-01') return;
    this.insightsMonth = value;
    this.loading.set(true);
    const session = this.session;
    try { await this.refreshInsights(session); }
    catch (error: unknown) { if (session === this.session) this.handleFailure(error); }
    finally { this.loading.set(false); }
  }

  private async refreshCards(session: number): Promise<void> {
    const cards = await firstValueFrom(this.http.get<CreditCard[]>('/api/cards', this.authHeaders()));
    if (session !== this.session) return;
    this.creditCards.set(cards);
    if (!cards.some(c => c.id === this.selectedCardId)) {
      this.selectedCardId = cards[0]?.id ?? '';
      this.resetCardPurchase();
    }
    this.cardPurchases.set([]);
    if (this.selectedCardId) {
      const id = this.selectedCardId;
      const purchases = await firstValueFrom(this.http.get<CardPurchase[]>('/api/cards/' + id + '/purchases', this.authHeaders()));
      if (session === this.session && id === this.selectedCardId) this.cardPurchases.set(purchases);
    }
  }

  selectCard(id: string): void {
    if (this.loading() || id === this.selectedCardId) return;
    if (this.purchaseRequestId && !window.confirm('Confira o histórico antes de abandonar a tentativa de compra. Trocar de cartão?')) return;
    this.selectedCardId = id;
    this.resetCardPurchase();
    this.cardPurchases.set([]);
    this.billWalletId = '';
    void this.reload();
  }

  private resetCardPurchase(): void {
    this.purchaseRequestId = '';
    this.purchaseForm = { description: '', amount: null, installments: 1, purchaseDate: '', firstBillMonth: '' };
  }

  createCreditCard(): void {
    const f = this.cardForm;
    if (!f.name.trim() || !this.validAmount(f.creditLimit) || !Number.isInteger(f.dueDay) || f.dueDay < 1 || f.dueDay > 31)
      return this.invalid('Informe nome, limite e dia de vencimento válidos.');
    if (this.loading() || this.needsRefresh()) return;
    if (!globalThis.crypto?.randomUUID) return this.invalid('Use uma conexão segura.');
    this.cardRequestId ||= globalThis.crypto.randomUUID();
    void this.mutate(() => this.post<{ id: string }>('cards', { ...f, requestId: this.cardRequestId }),
      'Cartão cadastrado.', data => {
        this.selectedCardId = data.id;
        this.cardRequestId = '';
        this.cardForm = { name: '', creditLimit: null, dueDay: 10 };
        this.resetCardPurchase();
      });
  }

  createCardPurchase(): void {
    const f = this.purchaseForm;
    const id = this.selectedCardId;
    if (!id || !f.description.trim() || !this.validAmount(f.amount) || !Number.isInteger(f.installments) ||
        f.installments < 1 || f.installments > 36 || !f.purchaseDate || !/^\d{4}-\d{2}$/.test(f.firstBillMonth))
      return this.invalid('Informe a compra, data, quantidade de parcelas e mês da primeira fatura.');
    if (this.loading() || this.needsRefresh()) return;
    if (!globalThis.crypto?.randomUUID) return this.invalid('Use uma conexão segura.');
    this.purchaseRequestId ||= globalThis.crypto.randomUUID();
    void this.mutate(() => this.post('cards/' + id + '/purchases', {
      ...f, firstBillMonth: f.firstBillMonth + '-01', requestId: this.purchaseRequestId
    }), 'Compra registrada. Sua carteira não foi movimentada.', () => this.resetCardPurchase());
  }

  clearCardRequest(): void {
    if (!window.confirm('Confira os registros antes de iniciar uma nova tentativa. Uma operação anterior pode ter sido salva.')) return;
    this.cardRequestId = '';
    this.resetCardPurchase();
    this.billRequestIds = {};
    this.cardForm = { name: '', creditLimit: null, dueDay: 10 };
  }

  payCardBill(bill: CardBill): void {
    const cardId = this.selectedCardId;
    const month = bill.month.slice(0, 7);
    if (!cardId || bill.isPaid || !this.billWalletId) return this.invalid('Selecione a carteira de pagamento.');
    if (this.loading() || this.needsRefresh()) return;
    if (!window.confirm('Confirme que a fatura inteira foi realmente paga hoje, e que esse valor ainda não foi registrado no DUO.')) return;
    if (!globalThis.crypto?.randomUUID) return this.invalid('Use uma conexão segura.');
    const key = cardId + ':' + month;
    this.billRequestIds[key] ||= globalThis.crypto.randomUUID();
    void this.mutate(() => this.post('cards/' + cardId + '/bills/' + month + '/pay',
      { requestId: this.billRequestIds[key], walletId: this.billWalletId, expectedAmount: bill.amount }),
      'Pagamento registrado. Limite liberado e saldo da carteira atualizado.', () => {
        delete this.billRequestIds[key];
        this.billWalletId = '';
      });
  }

  canCancelCardPurchase(purchase: CardPurchase): boolean {
    return !purchase.isCancelled && !purchase.installments.some(i => i.isPaid);
  }

  cancelCardPurchase(purchase: CardPurchase): void {
    if (purchase.isCancelled || purchase.installments.some(i => i.isPaid)) return;
    if (!window.confirm('Cancelar o registro desta compra? Isso não solicita um estorno ao banco.')) return;
    void this.mutate(() => this.post('cards/' + this.selectedCardId + '/purchases/' + purchase.id + '/cancel'),
      'Compra cancelada. Limite atualizado.');
  }

  cancelCardPayment(bill: CardBill): void {
    if (!bill.paymentId || !bill.isPaid) return;
    if (!window.confirm('Estornar apenas o lançamento incorreto no DUO? Não use esta opção se a fatura foi realmente paga e o pagamento continua válido.')) return;
    void this.mutate(() => this.post('cards/' + this.selectedCardId + '/payments/' + bill.paymentId + '/cancel'),
      'Lançamento estornado. Fatura reaberta.');
  }

  private async refreshGoals(session: number): Promise<void> {
    this.goals.set(null);
    this.goalHistory.set(null);
    const result = await firstValueFrom(this.http.get<GoalPage>('/api/goals?page=' + this.goalPage, this.authHeaders()));
    if (session === this.session && this.tab === 'goals') this.goals.set(result);
  }
  changeGoalPage(page: number): void {
    if (this.loading() || page < 1) return;
    this.goalPage = page;
    this.goalContribution = null;
    void this.reload();
  }
  async viewGoalHistory(id: string): Promise<void> {
    if (this.loading() || this.tab !== 'goals') return;
    this.loading.set(true);
    const session = this.session;
    this.goalHistory.set(null);
    try {
      const entries = await firstValueFrom(this.http.get<GoalEntry[]>('/api/goals/' + id + '/history', this.authHeaders()));
      if (session === this.session && this.tab === 'goals') this.goalHistory.set({ goalId: id, entries });
    } catch (error: unknown) {
      if (session === this.session) this.handleFailure(error);
    } finally { this.loading.set(false); }
  }
  createGoal(): void {
    const form = this.goalForm;
    if (form.title.trim().length < 2 || !this.validAmount(form.target)) return this.invalid('Informe um nome e valor válidos.');
    const coupleId = form.shared && this.couple()?.isLinked ? this.couple()?.coupleId : null;
    if (form.shared && !coupleId) return this.invalid('Vincule um casal antes de criar uma meta compartilhada.');
    if (form.shared && !window.confirm('O parceiro poderá consultar esta meta e suas contribuições, inclusive no histórico após desvincular. Continuar?')) return;
    this.goalRequestId ||= crypto.randomUUID();
    void this.mutate(() => this.post('goals', { requestId: this.goalRequestId, title: form.title.trim(),
      target: form.target, dueDate: form.dueDate || null, coupleId: coupleId || null }), 'Meta criada.', () => {
      this.goalForm = { title: '', target: null, dueDate: '', shared: false };
      this.goalRequestId = '';
      this.goalPage = 1;
    });
  }
  openGoalContribution(goal: Goal, withdrawal: boolean): void {
    if (this.loading() || this.needsRefresh() || goal.archived || !goal.writable) return;
    this.goalContribution = { id: goal.id, amount: null, withdrawal };
    this.contributionRequestId = crypto.randomUUID();
  }
  saveGoalContribution(goal: Goal): void {
    const form = this.goalContribution;
    if (!form || form.id !== goal.id || !this.validAmount(form.amount)) return this.invalid('Informe um valor válido.');
    if (form.amount > (form.withdrawal ? goal.ownSaved : Math.round((goal.target - goal.saved) * 100) / 100))
      return this.invalid('Valor superior ao disponível para esta operação.');
    this.contributionRequestId ||= crypto.randomUUID();
    void this.mutate(() => this.post('goals/' + goal.id + '/contributions', {
      requestId: this.contributionRequestId, amount: form.amount, withdrawal: form.withdrawal
    }), 'Contribuição registrada.', () => { this.goalContribution = null; this.contributionRequestId = ''; });
  }
  archiveGoal(goal: Goal): void {
    if (!goal.owner || !goal.writable || !window.confirm(goal.archived ? 'Reativar esta meta?' : 'Arquivar esta meta? O histórico será preservado.')) return;
    void this.mutate(() => this.post('goals/' + goal.id + '/archive', { archived: !goal.archived, expectedUpdatedAt: goal.updatedAt }),
      goal.archived ? 'Meta reativada.' : 'Meta arquivada.');
  }

  private async refreshBills(session: number): Promise<void> {
    this.bills.set(null);
    const data = await firstValueFrom(this.http.get<BillCalendarData>('/api/bills' +
      (this.billsMonth ? '?month=' + encodeURIComponent(this.billsMonth) : ''), this.authHeaders()));
    if (session === this.session && this.tab === 'bills') {
      this.bills.set(data);
      this.billsMonth = data.month;
      if (!this.billForm.dueDate) this.billForm.dueDate = data.today;
    }
  }
  billMonthLabel(value: string): string {
    const [year, month] = value.split('-');
    const names = ['Janeiro', 'Fevereiro', 'Março', 'Abril', 'Maio', 'Junho', 'Julho', 'Agosto', 'Setembro', 'Outubro', 'Novembro', 'Dezembro'];
    return (names[Number(month) - 1] ?? month) + ' de ' + year;
  }
  shiftBillsMonth(direction: number): void {
    if (this.loading() || !this.billsMonth || ![-1, 1].includes(direction)) return;
    const [year, month] = this.billsMonth.split('-').map(Number);
    const next = year * 12 + month - 1 + direction;
    const value = Math.floor(next / 12) + '-' + String(next % 12 + 1).padStart(2, '0');
    if (value < '1900-01' || value > '2100-12') return;
    this.billsMonth = value;
    this.billSettlement = null;
    void this.reload();
  }
  get billGroups(): { date: string; entries: ScheduledBill[] }[] {
    const groups = new Map<string, ScheduledBill[]>();
    for (const bill of this.bills()?.bills ?? []) {
      if (this.billFilter !== 'all' && (this.billFilter === 'pending'
        ? !['pending', 'overdue'].includes(bill.status) : bill.status !== this.billFilter)) continue;
      const entries = groups.get(bill.dueDate) ?? [];
      entries.push(bill);
      groups.set(bill.dueDate, entries);
    }
    return [...groups].map(([date, entries]) => ({ date, entries }));
  }
  billStatus(status: ScheduledBill['status']): string {
    return { pending: 'Pendente', overdue: 'Vencida', settled: 'Baixada', cancelled: 'Cancelada' }[status];
  }
  createBill(): void {
    const form = this.billForm;
    if (form.description.trim().length < 2 || !this.validAmount(form.amount) || !form.dueDate ||
      !Number.isInteger(form.months) || form.months < 1 || form.months > 24) return this.invalid('Informe os dados da conta.');
    if (!window.confirm(form.months > 1 ? 'Criar ' + form.months + ' vencimentos mensais?' : 'Criar este vencimento?')) return;
    this.billRequestId ||= crypto.randomUUID();
    void this.mutate(() => this.post('bills', { requestId: this.billRequestId, description: form.description.trim(),
      amount: form.amount, type: form.type, categoryId: form.categoryId || null, dueDate: form.dueDate, months: form.months }),
      'Conta registrada no calendário.', () => {
        this.billsMonth = form.dueDate.slice(0, 7);
        this.billForm = { description: '', amount: null, type: 2, categoryId: '', dueDate: '', months: 1 };
        this.billRequestId = '';
      });
  }
  openBillSettlement(bill: ScheduledBill): void {
    if (this.loading() || this.needsRefresh() || !['pending', 'overdue'].includes(bill.status)) return;
    const wallet = this.dashboard()?.wallets[0];
    this.billSettlement = { id: bill.id, walletId: wallet?.id ?? '', date: this.bills()?.today ?? '' };
  }
  settleBill(bill: ScheduledBill): void {
    const form = this.billSettlement;
    if (!form || form.id !== bill.id || !form.walletId || !form.date) return this.invalid('Escolha a carteira e a data efetiva.');
    if (!window.confirm('Registrar a baixa integral? Isso altera o saldo da carteira.')) return;
    void this.mutate(() => this.post('bills/' + bill.id + '/settle', {
      walletId: form.walletId, date: form.date, expectedUpdatedAt: bill.updatedAt
    }), 'Baixa registrada no extrato.', () => { this.billSettlement = null; });
  }
  changeBill(bill: ScheduledBill, action: 'reverse' | 'cancel'): void {
    if (!window.confirm(action === 'reverse' ? 'Estornar a baixa e reabrir esta conta? O saldo será atualizado.' : 'Cancelar este vencimento? Outros meses da série não serão alterados.')) return;
    void this.mutate(() => this.post('bills/' + bill.id + '/' + action, { expectedUpdatedAt: bill.updatedAt }),
      action === 'reverse' ? 'Baixa estornada.' : 'Conta cancelada.', () => { this.billSettlement = null; });
  }

  private photoSrc(value?: string | null): string | null {
    return value ? 'data:image/jpeg;base64,' + value : null;
  }

  get avatarSrc(): string | null { return this.photoSrc(this.photos()?.profile); }
  get coverSrc(): string | null {
    const photos = this.photos();
    return this.couple()?.isLinked && photos?.coupleId === this.couple()?.coupleId
      ? this.photoSrc(photos?.cover) : null;
  }
  memberAvatar(member: { userId: string; isMe: boolean }): string | null {
    if (member.isMe) return this.avatarSrc;
    const photos = this.photos();
    return this.couple()?.isLinked && photos?.coupleId === this.couple()?.coupleId &&
      photos?.partnerId === member.userId ? this.photoSrc(photos?.partner) : null;
  }

  initials(name: string): string {
    return name.trim().split(/\s+/).filter(Boolean).slice(0, 2).map(s => s.charAt(0).toUpperCase()).join('') || 'D';
  }

  get linkedDays(): number | null {
    const date = this.couple()?.linkedAt;
    if (!date) return null;
    const ms = Date.parse(date);
    return Number.isFinite(ms) ? Math.max(0, Math.floor((Date.now() - ms) / 86400000)) : null;
  }

  private clearSharedPhotos(): void {
    clearTimeout(this.photoTimer);
    const bundle = this.photos();
    if (bundle) this.photos.set({ enabled: bundle.enabled, profile: bundle.profile });
  }

  private async refreshPhotos(session: number): Promise<void> {
    this.clearSharedPhotos();
    try {
      const result = await firstValueFrom(this.http.get<PhotoBundle>('/api/photos/me', this.authHeaders()));
      if (session !== this.session) return;
      if (!this.couple()?.isLinked || result.coupleId !== this.couple()?.coupleId) {
        this.photos.set({ enabled: result.enabled, profile: result.profile });
      } else {
        this.photos.set(result);
        this.photoTimer = setTimeout(() => this.clearSharedPhotos(), 60000);
      }
    } catch (error: unknown) {
      if (session !== this.session) return;
      this.photos.set(null);
      if (error instanceof HttpErrorResponse && error.status === 401) throw error;
      // Personalization failure must never block access to finances.
    }
  }

  discardPhoto(): void {
    if (this.photoDraft) URL.revokeObjectURL(this.photoDraft.preview);
    this.photoDraft = null;
  }

  async preparePhoto(event: Event, kind: 'profile' | 'couple'): Promise<void> {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = '';
    if (!file || this.loading() || this.photoBusy()) return;
    if (file.size > 12 * 1024 * 1024) return this.invalid('Selecione uma foto de até 12 MB.');
    const coupleId = kind === 'couple' ? this.couple()?.coupleId : undefined;
    if (kind === 'couple' && (!coupleId || !this.couple()?.isLinked)) return;
    this.discardPhoto();
    this.photoBusy.set(true);
    this.error.set('');
    const session = this.session;
    const tab = this.tab;
    const url = URL.createObjectURL(file);
    try {
      const image = new Image();
      image.src = url;
      await image.decode();
      if (!image.naturalWidth || !image.naturalHeight || image.naturalWidth * image.naturalHeight > 40000000)
        throw new Error('invalid dimensions');
      const canvas = document.createElement('canvas');
      const scale = Math.min(1, 960 / Math.max(image.naturalWidth, image.naturalHeight));
      canvas.width = Math.max(1, Math.round(image.naturalWidth * scale));
      canvas.height = Math.max(1, Math.round(image.naturalHeight * scale));
      const ctx = canvas.getContext('2d');
      if (!ctx) throw new Error('canvas unavailable');
      ctx.fillStyle = '#ffffff';
      ctx.fillRect(0, 0, canvas.width, canvas.height);
      ctx.drawImage(image, 0, 0, canvas.width, canvas.height);
      let blob = await new Promise<Blob | null>(resolve => canvas.toBlob(resolve, 'image/jpeg', .82));
      if (blob && blob.size > 512 * 1024)
        blob = await new Promise<Blob | null>(resolve => canvas.toBlob(resolve, 'image/jpeg', .55));
      if (!blob || blob.size > 512 * 1024 || blob.type !== 'image/jpeg') throw new Error('invalid image');
      if (session !== this.session || this.tab !== tab || (kind === 'couple' && this.couple()?.coupleId !== coupleId)) return;
      this.photoDraft = { kind, blob, preview: URL.createObjectURL(blob), coupleId };
    } catch {
      if (session === this.session) this.error.set('Não foi possível abrir a imagem. Tente uma foto JPG, PNG ou WebP.');
    } finally {
      URL.revokeObjectURL(url);
      this.photoBusy.set(false);
    }
  }

  savePhoto(): void {
    const draft = this.photoDraft;
    if (!draft || this.photoBusy() || this.loading() || this.needsRefresh()) return;
    if (draft.kind === 'couple' && (!this.couple()?.isLinked || draft.coupleId !== this.couple()?.coupleId)) {
      this.discardPhoto();
      return this.invalid('O vínculo mudou. Atualize o espaço do casal.');
    }
    if (!window.confirm(draft.kind === 'couple' ? 'Salvar esta foto para os dois integrantes? Use somente imagens que ambos concordam em compartilhar.' : 'Salvar esta foto de perfil? Seu parceiro atual poderá vê-la.')) return;
    const body = new FormData();
    body.append('photo', draft.blob, 'photo.jpg');
    const path = draft.kind === 'profile' ? '/api/photos/profile' : '/api/photos/couples/' + draft.coupleId;
    void this.mutate(() => firstValueFrom(this.http.put(path, body, this.authHeaders())), 'Foto atualizada!', () => this.discardPhoto());
  }

  removePhoto(kind: 'profile' | 'couple'): void {
    const id = this.couple()?.coupleId;
    if (kind === 'couple' && !id) return;
    if (!window.confirm('Remover a foto?')) return;
    const path = kind === 'profile' ? '/api/photos/profile' : '/api/photos/couples/' + id;
    void this.mutate(() => firstValueFrom(this.http.delete(path, this.authHeaders())), 'Foto removida.', () => this.discardPhoto());
  }

  async copyInvitation(): Promise<void> {
    const token = this.invitation()?.token;
    if (!token) return;
    try {
      await navigator.clipboard.writeText(token);
      this.notice.set('Convite copiado. Compartilhe apenas com a pessoa escolhida.');
    } catch { this.error.set('Copie o código manualmente pelo campo do convite.'); }
  }

  private async discoverAdmin(session: number): Promise<void> {
    try {
      const data = await firstValueFrom(this.http.get<{ available: boolean }>('/api/admin/status', this.authHeaders()));
      if (session === this.session) this.adminAvailable.set(data.available === true);
    } catch {
      if (session === this.session) this.adminAvailable.set(false);
    }
  }

  openAdmin(): void {
    if (!this.adminAvailable() || this.loading()) return;
    this.selectTab('admin');
  }

  private adminHeaders(token = this.adminToken) {
    return { headers: new HttpHeaders({ Authorization: 'Bearer ' + this.accessToken, 'X-Duo-Admin-Session': token }) };
  }

  closeAdmin(): void {
    const headers = this.adminHeaders();
    const hadToken = !!this.adminToken;
    ++this.adminGeneration;
    clearTimeout(this.adminTimer);
    this.adminToken = '';
    this.adminUnlocked.set(false);
    this.adminBusy.set(false);
    this.adminOverview.set(null);
    this.adminResults.set(null);
    this.adminDetails.set(null);
    this.adminSupport.set([]);this.adminErasureEnabled.set(false);this.adminReply='';this.adminSupportId='';
    this.adminPassword = '';
    this.adminCode = '';
    this.adminQuery = '';
    this.adminReason = '';
    this.courtesyDays = 30;
    this.courtesyPermanent = false;
    if (hadToken) void firstValueFrom(this.http.post('/api/admin/lock', {}, headers)).catch(() => {});
  }

  async unlockAdmin(): Promise<void> {
    if (!this.adminAvailable() || this.adminBusy() || this.tab !== 'admin' || !this.adminPassword || !/^\d{6}$/.test(this.adminCode)) return;
    const generation = this.adminGeneration;
    const session = this.session;
    const auth = this.authHeaders();
    this.adminBusy.set(true);
    this.error.set('');
    try {
      const result = await firstValueFrom(this.http.post<{ token: string; expiresAt: string }>('/api/admin/unlock',
        { password: this.adminPassword, code: this.adminCode }, auth));
      if (session !== this.session || generation !== this.adminGeneration || this.tab !== 'admin') {
        void firstValueFrom(this.http.post('/api/admin/lock', {}, { headers: auth.headers.set('X-Duo-Admin-Session', result.token) })).catch(() => {});
        return;
      }
      const ttl = Date.parse(result.expiresAt) - Date.now();
      if (!Number.isFinite(ttl) || ttl <= 0) return this.invalid('Sessão administrativa expirada.');
      this.adminToken = result.token;
      this.adminUnlocked.set(true);
      this.adminTimer = setTimeout(() => {
        this.closeAdmin();
        this.notice.set('Sessão administrativa encerrada. Autentique-se novamente.');
      }, Math.min(ttl, 300000));
    } catch (error: unknown) {
      if (generation === this.adminGeneration && session === this.session) this.error.set(this.message(error));
    } finally {
      if (generation === this.adminGeneration && session === this.session) {
        this.adminPassword = '';
        this.adminCode = '';
        this.adminBusy.set(false);
      }
    }
  }

  private async adminRead<T>(path: string, body: object, apply: (result: T) => void): Promise<void> {
    if (!this.adminUnlocked() || this.tab !== 'admin' || this.adminBusy()) return;
    if (this.adminReason.trim().length < 8) return this.invalid('Informe o motivo da consulta, sem senhas ou dados desnecessários.');
    const generation = this.adminGeneration;
    const session = this.session;
    this.adminBusy.set(true);
    this.error.set('');
    this.notice.set('');
    try {
      const data = await firstValueFrom(this.http.post<T>('/api/admin/' + path, { ...body, reason: this.adminReason.trim() }, this.adminHeaders()));
      if (generation === this.adminGeneration && session === this.session) apply(data);
    } catch (error: unknown) {
      if (generation === this.adminGeneration && session === this.session) {
        if (error instanceof HttpErrorResponse && [401, 403].includes(error.status)) this.closeAdmin();
        this.error.set(this.message(error));
      }
    } finally {
      if (generation === this.adminGeneration && session === this.session) this.adminBusy.set(false);
    }
  }

  loadAdminOverview(): void {
    void this.adminRead<AdminOverview>('overview', {}, data => this.adminOverview.set(data));
  }
  searchAdminUsers(page = 1): void {
    this.adminDetails.set(null);
    this.adminResults.set(null);
    void this.adminRead<{ total: number; page: number; pageSize: number; users: AdminAccount[] }>('users/search',
      { query: this.adminQuery.trim(), page }, data => this.adminResults.set(data));
  }
  viewAdminUser(id: string): void {
    this.adminDetails.set(null);
    void this.adminRead<AdminDetails>('users/' + id + '/details', {}, data => this.adminDetails.set(data));
  }
  sendAdminRecovery(id: string): void {
    if (!window.confirm('Enviar link de recuperação somente ao e-mail cadastrado? O cliente escolherá a senha.')) return;
    void this.adminRead<{ message: string }>('users/' + id + '/send-recovery', {}, data => this.notice.set(data.message));
  }

  changeCourtesy(id: string, operation: 'grant' | 'revoke'): void {
    const detail = this.adminDetails();
    if (!detail?.courtesyEnabled || detail.account.userId !== id || this.adminBusy()) return;
    const days = operation === 'grant' && !this.courtesyPermanent ? this.courtesyDays : null;
    if (operation === 'grant' && !this.courtesyPermanent && (days === null || !Number.isInteger(days) || days < 1 || days > 3650))
      return this.invalid('Informe de 1 a 3650 dias.');
    const duration = days === null ? 'sem vencimento' : 'por ' + days + ' dias';
    if (!window.confirm((operation === 'grant' ? 'Conceder acesso de cortesia ' + duration + '?' : 'Revogar o passe de cortesia?') + '\nConta: ' + detail.account.email)) return;
    void this.adminRead<{ message: string }>('users/' + id + '/courtesy/' + operation,
      { confirmUserId: id, days, permanent: operation === 'grant' && this.courtesyPermanent }, result => {
        this.adminDetails.set(null);
        this.courtesyDays = 30;
        this.courtesyPermanent = false;
        this.notice.set(result.message + ' Consulte os detalhes novamente.');
      });
  }

  maintainAdminUser(id: string, operation: 'revoke-sessions' | 'unlock-account' | 'require-password-reset'): void {
    const detail = this.adminDetails();
    if (!detail?.maintenanceEnabled || detail.account.userId !== id || this.adminBusy()) return;
    const descriptions = {
      'revoke-sessions': 'Revogar as sessões atuais desta conta?',
      'unlock-account': 'Remover o bloqueio e zerar as tentativas falhas desta conta?',
      'require-password-reset': 'Invalidar a senha atual e encerrar as sessões? O titular precisará criar outra senha pelo e-mail confirmado. Se o envio falhar, será preciso reenviar a recuperação.'
    };
    if (!window.confirm(descriptions[operation] + '\nConta: ' + detail.account.email)) return;
    void this.adminRead<{ message: string; recoverySent: boolean | null }>(
      'users/' + id + '/maintenance/' + operation, { confirmUserId: id }, result => {
        this.adminDetails.set(null);
        this.notice.set(result.message + ' Consulte os detalhes novamente.');
      });
  }

  private authHeaders() {
    return { headers: new HttpHeaders({ Authorization: 'Bearer ' + this.accessToken }) };
  }

  private async refresh(): Promise<void> {
    this.clearCoupleSummary();
    this.clearSharedPhotos();
    const session = this.session;
    const options = this.authHeaders();
    const [dashboard, couple, loanData, categories, statement, allWallets, postings, previousLoans, previousPostings] = await Promise.all([
      firstValueFrom(this.http.get<Dashboard>('/api/dashboard', options)),
      firstValueFrom(this.http.get<Couple>('/api/couples/me', options)),
      firstValueFrom(this.http.get<{ loans: Loan[] }>('/api/loans?pageSize=100&scope=current', options)),
      firstValueFrom(this.http.get<Category[]>('/api/categories', options)),
      this.fetchStatement(1),
      firstValueFrom(this.http.get<Wallet[]>('/api/wallets?includeArchived=true', options)),
      firstValueFrom(this.http.get<{ loanId: string; sourceId: string; repayment: boolean; walletId: string; walletName: string; isConfirmed: boolean; updatedAt: string | null; notes: string | null }[]>('/api/loans/wallet-postings?scope=current', options)),
      firstValueFrom(this.http.get<{ loans: Loan[] }>('/api/loans?pageSize=100&scope=previous', options)),
      firstValueFrom(this.http.get<{ loanId: string; sourceId: string; repayment: boolean; walletId: string; walletName: string; isConfirmed: boolean; updatedAt: string | null; notes: string | null }[]>('/api/loans/wallet-postings?scope=previous', options))
    ]);
    if (session !== this.session) return;
    this.dashboard.set(dashboard);
    if (this.couple()?.coupleId !== couple.coupleId) {
      if (this.invitation()?.coupleId !== couple.coupleId) this.invitation.set(null);
      if (this.panel === 'loan') this.closePanel();
      this.confirmingLoanId = '';
      this.confirmWalletId = '';
      this.eventForm = null;
      this.postingForm = null;
      this.loanDraftCoupleId = '';
      this.loanForm = { description: '', notes: '', dueDate: '', sourceWalletId: '', items: [{ description: '', amount: null }] };
      this.loanRequestId = '';
    }
    this.couple.set(couple);
    this.loans.set([...new Map([...loanData.loans, ...previousLoans.loans].map(loan => [loan.id, loan])).values()]);
    this.categories.set(categories);
    this.allWallets.set(allWallets);
    this.loanPostings.set([...postings, ...previousPostings]);
    this.statement.set(statement);
    this.statementMonth = statement.month;
    this.privacy = { ...(couple.privacy ?? { shareBalance: false, shareIncome: false, shareExpenses: false }) };
    if (couple.status !== 'PendingInvitation') this.invitation.set(null);
    await this.refreshPhotos(session);
    await this.refreshMembership(session);
    await this.refreshExtras(session);
    if (session !== this.session) return;
    if (this.tab === 'insights') await this.refreshInsights(session);
    if (this.tab === 'cards') await this.refreshCards(session);
    if (this.tab === 'goals') await this.refreshGoals(session);
    if (this.tab === 'bills') await this.refreshBills(session);
    if (session !== this.session) return;
    this.needsRefresh.set(false);
    if (this.tab === 'couple' && couple.isLinked) {
      await this.refreshCoupleSummary(session, dashboard.month);
    }
  }

  private async refreshCoupleSummary(session: number, month: string): Promise<void> {
    const coupleId = this.couple()?.coupleId;
    if (!coupleId) return;
    try {
      const summary = await firstValueFrom(this.http.get<CoupleSummary>(
        '/api/couples/dashboard?month=' + encodeURIComponent(month) + '&coupleId=' + encodeURIComponent(coupleId), this.authHeaders()
      ));
      if (session !== this.session || this.tab !== 'couple' || this.couple()?.coupleId !== coupleId) return;
      this.coupleSummary.set(summary);
      this.summaryTimer = setTimeout(() => {
        this.coupleSummary.set(null);
        this.coupleSummaryMessage.set('Resumo ocultado para proteger a privacidade. Atualize para consultar novamente.');
      }, 60000);
    } catch (error: unknown) {
      if (session !== this.session || this.tab !== 'couple') return;
      if (error instanceof HttpErrorResponse && error.status === 401) {
        this.handleFailure(error);
        return;
      }
      this.coupleSummaryMessage.set('Resumo compartilhado indisponível. Atualize os dados para tentar novamente.');
    }
  }

  private message(error: unknown): string {
    if (error instanceof HttpErrorResponse) {
      if (error.status === 401) return 'E-mail, senha ou sessão inválida. Entre novamente.';
      if (error.status === 403) return error.error?.code === 'EMAIL_NOT_VERIFIED' ? 'Confirme seu e-mail para entrar. Você pode reenviar a confirmação.' : error.error?.message === 'Cadastro temporariamente indisponivel.' ? 'Cadastro temporariamente indisponivel.' : 'Você não tem permissão para esta operação.';
      if (error.status === 429) return 'Muitas tentativas. Tente novamente em instantes.';
      if (error.status === 0 || error.status >= 500) return 'Não foi possível confirmar a operação. Consulte os dados antes de tentar novamente.';
      const body = error.error;
      if (body && typeof body.message === 'string') {
        const details = Array.isArray(body.errors) ? body.errors.filter((x: unknown) => typeof x === 'string').join(' ') : '';
        return [body.message, details].filter(Boolean).join(' ');
      }
      if (error.status === 404) return 'Registro não encontrado.';
      if (error.status === 409) return 'Operação em conflito com os dados atuais.';
      if (error.status === 400) return 'Confira os dados informados.';
    }
    return 'Ocorreu um erro inesperado.';
  }

  async login(): Promise<void> {
    if (this.loading()) return;
    this.loading.set(true);
    this.error.set('');
    this.notice.set('');
    const session = ++this.session;
    try {
      const auth = await firstValueFrom(this.http.post<AuthResponse>('/api/auth/login', {
        email: this.email.trim(), password: this.password
      }));
      if (session !== this.session) return;
      this.accessToken = auth.accessToken;
      await this.refresh();
      if (session !== this.session) return;
      this.userName.set(auth.name);
      this.myUserId.set(auth.userId);
      await this.discoverAdmin(session);
      if (session !== this.session) return;
      const ttl = Date.parse(auth.expiresAt) - Date.now();
      if (!Number.isFinite(ttl) || ttl <= 0) {
        this.logout();
        this.error.set('Sessão expirada. Entre novamente.');
        return;
      }
      this.expiryTimer = setTimeout(() => {
        this.logout();
        this.error.set('Sua sessão expirou. Entre novamente.');
      }, ttl);
    } catch (error: unknown) {
      if (session === this.session) {
        const email = this.email;
        this.logout();
        this.email = email;
        this.error.set(this.message(error));
      }
    } finally {
      this.password = '';
      this.loading.set(false);
    }
  }

  async register(): Promise<void> {
    if (this.loading() || !this.authOptions()?.registrationAllowed) return;
    if (!this.validNewPassword(this.password)) return this.invalid('Use pelo menos 6 caracteres, uma letra e um número.');
    if (this.password !== this.repeatPassword) return this.invalid('As senhas precisam ser iguais.');
    this.loading.set(true);
    this.error.set('');
    this.notice.set('');
    try {
      const result = await firstValueFrom(this.http.post<{ requiresVerification: boolean }>('/api/auth/register', {
        name: this.registerName.trim(), email: this.email.trim(), password: this.password
      }));
      this.registering = false;
      this.registerName = '';
      this.notice.set(result.requiresVerification ? 'Se a conta estiver pendente, solicitaremos a confirmação por e-mail. Confira o spam; se já confirmou, entre normalmente ou recupere a senha.' : 'Conta criada! Entre com seu e-mail e senha.');
    } catch (error: unknown) {
      this.error.set(this.message(error));
    } finally {
      this.password = '';
      this.repeatPassword = '';
      this.loading.set(false);
    }
  }

  toggleRegister(): void {
    if (!this.registering && !this.authOptions()?.registrationAllowed) return;
    this.accountAction = 'none';
    this.actionToken = '';
    this.repeatPassword = '';
    this.registering = !this.registering;
    this.error.set('');
    this.notice.set('');
    this.password = '';
  }

  logout(): void {
    this.closeAdmin();
    this.adminAvailable.set(false);
    this.balanceHidden.set(false);
    this.session++;
    clearTimeout(this.expiryTimer);
    this.accessToken = '';
    this.email = '';
    this.password = '';
    this.registerName = '';
    this.registering = false;
    this.accountAction = 'none';
    this.actionToken = '';
    this.repeatPassword = '';
    this.profileName = '';
    this.currentPassword = '';
    this.newPassword = '';
    this.confirmNewPassword = '';
    this.exportPassword = '';
    this.userName.set('');
    this.myUserId.set('');
    this.reminderPreference.set(null);
    this.budgetPage.set(null);this.planningAlerts.set(null);this.cashReport.set(null);this.supportTickets.set([]);
    this.planningMonth='';this.reportMonth='';this.budgetCategory='';this.budgetLimit=null;
    this.supportKind='support';this.supportMessage='';this.supportPassword='';this.supportRequestId='';this.supportFingerprint='';
    this.membership.set(null);
    this.planQuotes.set(null);
    this.billingBusy.set(false);
    this.billingSeatCode = '';
    this.billingInvite.set(null);
    this.dashboard.set(null);
    this.discardPhoto();
    this.clearSharedPhotos();
    this.photos.set(null);
    this.clearBills();
    this.clearGoals();
    this.creditCards.set([]);
    this.cardPurchases.set([]);
    this.selectedCardId = '';
    this.cardForm = { name: '', creditLimit: null, dueDay: 10 };
    this.cardRequestId = '';
    this.billRequestIds = {};
    this.billWalletId = '';
    this.resetCardPurchase();
    this.insights.set(null);
    this.insightsMessage.set('');
    this.insightsMonth = '';
    this.couple.set(null);
    this.clearCoupleSummary();
    this.loans.set([]);
    this.categories.set([]);
    this.allWallets.set([]);
    this.loanPostings.set([]);
    this.confirmingLoanId = '';
    this.confirmWalletId = '';
    this.loanRequestId = '';
    this.adjustmentForm = null;
    this.statementWalletId = '';
    this.postingForm = null;
    this.editingWallet = null;
    this.statement.set(null);
    this.statementMonth = '';
    this.invitation.set(null);
    this.error.set('');
    this.notice.set('');
    this.needsRefresh.set(false);
    this.tab = 'home';
    this.financeView = 'statement';
    this.loanView = 'active';
    this.loanScope = 'all';
    this.loanDraftCoupleId = '';
    this.panel = '';
    this.coupleName = '';
    this.inviteInput = '';
    this.privacy = { shareBalance: false, shareIncome: false, shareExpenses: false };
    this.resetForms();
  }

  private resetForms(): void {
    this.editingEntry = null;
    this.resetTransfer();
    this.walletForm = { name: '', type: 4, initialBalance: 0, color: '#173f35' };
    this.categoryForm = { name: '', type: 2, icon: 'wallet', color: '#173f35' };
    this.transactionForm = { walletId: '', categoryId: '', description: '', amount: null, type: 2, date: '', notes: '' };
    this.loanForm = { description: '', notes: '', dueDate: '', sourceWalletId: '', items: [{ description: '', amount: null }] };
    this.eventForm = null;
  }

  selectFinance(view: typeof this.financeView): void {
    if (this.loading()) return;
    this.selectTab('finance');
    this.financeView = view;
  }

  selectLoanView(view: typeof this.loanView): void {
    if (this.loading()) return;
    this.loanView = view;
    this.confirmingLoanId = '';
    this.confirmWalletId = '';
    this.eventForm = null;
    this.postingForm = null;
  }

  selectLoanScope(scope: typeof this.loanScope): void {
    if (this.loading()) return;
    this.loanScope = scope;
    this.selectLoanView(this.loanView);
  }

  get visibleLoans(): Loan[] {
    return this.loans().filter(loan => {
      if (this.loanScope === 'current' && loan.isFormerCouple) return false;
      if (this.loanScope === 'previous' && !loan.isFormerCouple) return false;
      if (this.loanView === 'pending') return loan.status === 'PendingConfirmation';
      if (this.loanView === 'history') return ['Settled', 'Rejected', 'Cancelled'].includes(loan.status);
      return ['Open', 'PartiallySettled'].includes(loan.status);
    });
  }

  get pendingLoanCount(): number {
    return this.loans().filter(loan => !loan.isLender && loan.status === 'PendingConfirmation').length;
  }

  showLoans(view: typeof this.loanView = 'active'): void {
    this.selectTab('loans');
    this.loanScope = 'all';
    this.selectLoanView(view);
  }

  selectTab(tab: typeof this.tab): void {
    if (this.loading()) return;
    if (tab === 'admin' && !this.adminAvailable()) return;
    if (this.tab === 'admin' && tab !== 'admin') this.closeAdmin();
    this.clearCoupleSummary();
    this.insights.set(null);
    this.insightsMessage.set('');
    if (tab === 'insights') this.insightsMonth = '';
    this.clearGoals();
    this.clearBills();
    this.discardPhoto();
    if (tab !== 'couple' && tab !== 'home') this.clearSharedPhotos();
    this.billingInvite.set(null);
    this.billingSeatCode = '';
    this.supportPassword='';
    this.tab = tab;
    window.scrollTo({ top: 0, behavior: 'auto' });
    this.panel = '';
    this.editingEntry = null;
    this.editingWallet = null;
    this.adjustmentForm = null;
    this.postingForm = null;
    this.eventForm = null;
    if (tab === 'account') this.profileName = this.userName();
    this.currentPassword = '';
    this.newPassword = '';
    this.confirmNewPassword = '';
    this.exportPassword = '';
    if (tab === 'couple' || tab === 'insights' || tab === 'cards' || tab === 'goals' || tab === 'bills' || tab === 'account' || tab === 'home' || tab === 'plus' || tab === 'planning' || tab === 'reports' || tab === 'support') void this.reload();
  }

  openPanel(panel: typeof this.panel, type = 2): void {
    this.clearCoupleSummary();
    this.editingEntry = null;
    this.editingWallet = null;
    this.adjustmentForm = null;
    if (panel === 'loan') {
      const coupleId = this.couple()?.coupleId;
      if (!this.couple()?.isLinked || !coupleId) return this.invalid('Vincule um casal antes de emprestar.');
      if (this.loanDraftCoupleId !== coupleId) {
        this.loanForm = { description: '', notes: '', dueDate: '', sourceWalletId: '', items: [{ description: '', amount: null }] };
        this.loanRequestId = '';
      }
      this.loanDraftCoupleId = coupleId;
    }
    if (panel === 'wallet') this.walletForm = { name: '', type: 4, initialBalance: 0, color: '#173f35' };
    this.panel = panel;
    this.tab = panel === 'loan' ? 'loans' : 'finance';
    this.financeView = panel === 'wallet' ? 'wallets' : panel === 'category' ? 'categories' : 'statement';
    this.error.set('');
    this.notice.set('');
    window.scrollTo({ top: 0, behavior: 'auto' });
    if (panel === 'transaction') {
      this.transactionForm = { walletId: this.dashboard()?.wallets[0]?.id ?? '', categoryId: '', description: '', amount: null, type, date: '', notes: '' };
    }
    if (panel === 'transfer' && !this.transferRequestId) {
      const wallets = this.dashboard()?.wallets ?? [];
      this.transferForm.sourceWalletId = wallets[0]?.id ?? '';
      this.transferForm.destinationWalletId = wallets[1]?.id ?? '';
    }
  }

  closePanel(): void {
    this.panel = '';
    this.editingEntry = null;
    this.editingWallet = null;
    window.scrollTo({ top: 0, behavior: 'auto' });
  }

  private validAmount(value: number | null, signed = false): value is number {
    return value !== null && Number.isFinite(value) && (signed || value > 0) &&
      Math.abs(value) <= 999999999.99 && Math.abs(value * 100 - Math.round(value * 100)) < 0.0001;
  }

  private invalid(message: string): void {
    this.error.set(message);
    this.notice.set('');
    window.scrollTo({ top: 0, behavior: 'auto' });
  }

  async reload(): Promise<void> {
    if (this.loading()) return;
    this.loading.set(true);
    this.error.set('');
    const session = this.session;
    try {
      await this.refresh();
    } catch (error: unknown) {
      if (session === this.session) this.handleFailure(error);
    } finally {
      this.loading.set(false);
    }
  }

  private fetchStatement(page: number): Promise<Statement> {
    const month = this.statementMonth ? '&month=' + encodeURIComponent(this.statementMonth) : '';
    const wallet = this.statementWalletId ? '&walletId=' + encodeURIComponent(this.statementWalletId) : '';
    return firstValueFrom(this.http.get<Statement>('/api/transactions?pageSize=20&page=' + page + month + wallet, this.authHeaders()));
  }

  async loadStatement(page = 1): Promise<void> {
    if (this.loading()) return;
    this.loading.set(true);
    this.error.set('');
    const session = this.session;
    try {
      const data = await this.fetchStatement(page);
      if (session !== this.session) return;
      this.statement.set(data);
      this.statementMonth = data.month;
    } catch (error: unknown) {
      if (session === this.session) this.handleFailure(error);
    } finally {
      this.loading.set(false);
    }
  }

  private handleFailure(error: unknown): void {
    if (error instanceof HttpErrorResponse && error.status === 401) this.logout();
    this.error.set(this.message(error));
    window.scrollTo({ top: 0, behavior: 'auto' });
  }

  private async mutate<T>(request: () => Promise<T>, success: string, after?: (data: T) => void): Promise<void> {
    if (this.loading() || this.needsRefresh()) return;
    this.loading.set(true);
    this.notice.set('');
    this.error.set('');
    const session = this.session;
    try {
      let result: T;
      try {
        result = await request();
      } catch (error: unknown) {
        if (session !== this.session) return;
        if (error instanceof HttpErrorResponse && (error.status === 0 || error.status >= 500)) {
          this.needsRefresh.set(true);
        }
        this.handleFailure(error);
        return;
      }
      if (session !== this.session) return;
      after?.(result);
      this.notice.set(success);
      try {
        await this.refresh();
      } catch (error: unknown) {
        if (session !== this.session) return;
        if (error instanceof HttpErrorResponse && error.status === 401) {
          this.handleFailure(error);
          return;
        }
        this.needsRefresh.set(true);
        this.error.set('Operação salva, mas não foi possível atualizar os dados. Atualize antes de continuar.');
      }
    } finally {
      this.loading.set(false);
    }
  }

  private post<T>(path: string, body: unknown = null): Promise<T> {
    return firstValueFrom(this.http.post<T>('/api/' + path, body, this.authHeaders()));
  }

  openWalletStatement(wallet: Wallet): void {
    this.selectFinance('statement');
    this.statementWalletId = wallet.id;
    void this.loadStatement();
  }

  editWallet(wallet: Wallet): void {
    this.openPanel('wallet');
    this.editingWallet = wallet;
    this.walletForm = { name: wallet.name, type: wallet.type, initialBalance: wallet.initialBalance, color: wallet.color };
  }

  setWalletStatus(wallet: Wallet): void {
    if (wallet.isActive && wallet.balance !== 0) return this.invalid('Zere o saldo antes de arquivar.');
    if (!window.confirm(wallet.isActive ? 'Arquivar esta carteira? O histórico será mantido.' : 'Reativar esta carteira?')) return;
    void this.mutate(() => firstValueFrom(this.http.put('/api/wallets/' + wallet.id + '/status',
      { isActive: !wallet.isActive, expectedUpdatedAt: wallet.updatedAt }, this.authHeaders())),
      wallet.isActive ? 'Carteira arquivada.' : 'Carteira reativada.');
  }

  posting(loanId: string, sourceId: string, repayment: boolean) {
    return this.loanPostings().find(p => p.loanId === loanId && p.sourceId === sourceId && p.repayment === repayment);
  }

  cancelPosting(loanId: string, sourceId: string, repayment: boolean): void {
    const entry = this.posting(loanId, sourceId, repayment);
    if (!entry?.isConfirmed) return;
    const reason = window.prompt('Motivo do estorno de caixa (a dívida não será alterada):');
    if (!reason?.trim()) return;
    if (reason.trim().length > 200) return this.invalid('O motivo deve ter até 200 caracteres.');
    void this.mutate(() => this.post('loans/' + loanId + '/wallet-postings/' + sourceId + '/cancel?repayment=' + repayment,
      { reason: reason.trim(), expectedUpdatedAt: entry.updatedAt }), 'Lançamento estornado. A dívida permanece igual.');
  }

  startAdjustment(wallet: Wallet): void {
    if (!wallet.isActive) return;
    this.adjustmentForm = { wallet, actualBalance: wallet.balance, reason: '' };
  }

  saveAdjustment(): void {
    const f = this.adjustmentForm;
    if (!f || !this.validAmount(f.actualBalance, true) || !f.reason.trim()) return this.invalid('Informe o saldo real e o motivo.');
    if (!window.confirm('Registrar a diferença como ajuste de saldo, sem receita ou despesa?')) return;
    void this.mutate(() => this.post('wallets/' + f.wallet.id + '/adjustments', {
      expectedBalance: f.wallet.balance, actualBalance: f.actualBalance,
      expectedUpdatedAt: f.wallet.updatedAt, reason: f.reason.trim()
    }), 'Saldo ajustado.', () => this.adjustmentForm = null);
  }

  get loanTotal(): number {
    return this.loanForm.items.reduce((total, item) => total + (Number(item.amount) || 0), 0);
  }

  get loanSourceWallet(): Wallet | undefined {
    return this.dashboard()?.wallets.find(w => w.id === this.loanForm.sourceWalletId);
  }

  resetLoanDraft(): void {
    if (this.loanRequestId && !window.confirm('Confira a lista de empréstimos: a tentativa anterior pode ter sido salva. Iniciar outro empréstimo?')) return;
    this.loanRequestId = '';
    this.loanForm = { description: '', notes: '', dueDate: '', sourceWalletId: '', items: [{ description: '', amount: null }] };
  }

  canPostLoan(loan: Loan): boolean {
    return ['Open', 'PartiallySettled', 'Settled'].includes(loan.status) || (loan.isLender && loan.status === 'PendingConfirmation');
  }

  startPosting(loan: Loan, sourceId: string, amount: number, repayment: boolean): void {
    this.postingForm = { loanId: loan.id, sourceId, repayment, amount,
      incoming: repayment ? loan.isLender : !loan.isLender, walletId: '',
      expectedUpdatedAt: this.posting(loan.id, sourceId, repayment)?.updatedAt ?? null };
    window.requestAnimationFrame(() => document.getElementById('postingWallet' + loan.id)?.scrollIntoView({ block: 'center' }));
  }

  savePosting(): void {
    const f = this.postingForm;
    if (!f || !f.walletId) return this.invalid('Selecione sua carteira.');
    if (!window.confirm('Confirme que este dinheiro realmente ' + (f.incoming ? 'entrou' : 'saiu') + ' da sua carteira e ainda não foi lançado no DUO.')) return;
    void this.mutate(() => this.post('loans/' + f.loanId + '/wallet-postings/' + f.sourceId + '?repayment=' + f.repayment,
      { walletId: f.walletId, expectedUpdatedAt: f.expectedUpdatedAt }), 'Valor registrado na carteira.', () => this.postingForm = null);
  }

  createWallet(): void {
    const f = this.walletForm;
    if (!f.name.trim() || !this.validAmount(f.initialBalance, true)) return this.invalid('Informe o nome e um saldo inicial válido.');
    const entry = this.editingWallet;
    void this.mutate(() => entry ? firstValueFrom(this.http.put('/api/wallets/' + entry.id, { name: f.name.trim(), type: f.type, color: f.color, expectedUpdatedAt: entry.updatedAt }, this.authHeaders())) : this.post('wallets', { ...f, name: f.name.trim() }), entry ? 'Carteira atualizada.' : 'Carteira criada.', () => {
      this.walletForm = { name: '', type: 4, initialBalance: 0, color: '#173f35' };
      this.closePanel();
    });
  }

  createCategory(): void {
    const f = this.categoryForm;
    if (!f.name.trim()) return this.invalid('Informe o nome da categoria.');
    void this.mutate(() => this.post('categories', { ...f, name: f.name.trim() }), 'Categoria criada.', () => {
      this.categoryForm.name = '';
      this.panel = '';
    });
  }

  filteredCategories(): Category[] {
    return this.categories().filter(x => x.type === this.transactionForm.type);
  }

  createTransaction(): void {
    const f = this.transactionForm;
    if (!f.walletId || !f.description.trim() || !this.validAmount(f.amount)) return this.invalid('Informe carteira, descrição e valor positivo com até duas casas decimais.');
    const body = { ...f, description: f.description.trim(), categoryId: f.categoryId || null, date: f.date || null };
    const entry = this.editingEntry;
    void this.mutate(
      () => entry
        ? firstValueFrom(this.http.put('/api/transactions/' + entry.id, { ...body, expectedUpdatedAt: entry.updatedAt }, this.authHeaders()))
        : this.post('transactions', body),
      entry ? 'Movimentação atualizada.' : 'Movimentação registrada.',
      () => {
        this.transactionForm = { walletId: '', categoryId: '', description: '', amount: null, type: 2, date: '', notes: '' };
        this.closePanel();
      });
  }

  editTransaction(entry: StatementEntry): void {
    if (!entry.canEdit || this.loading() || this.needsRefresh()) return;
    this.openPanel('transaction', entry.type);
    this.editingEntry = entry;
    this.transactionForm = {
      walletId: entry.walletId, categoryId: entry.categoryId ?? '',
      description: entry.description, amount: entry.amount, type: entry.type,
      date: entry.date, notes: entry.notes ?? ''
    };
    window.scrollTo({ top: 0, behavior: 'smooth' });
  }

  deleteTransaction(entry: StatementEntry): void {
    if (!entry.canEdit || !window.confirm('Excluir esta movimentação? O saldo será recalculado.')) return;
    const query = entry.updatedAt ? '?expectedUpdatedAt=' + encodeURIComponent(entry.updatedAt) : '';
    void this.mutate(() => firstValueFrom(this.http.delete('/api/transactions/' + entry.id + query, this.authHeaders())),
      'Movimentação excluída.', () => this.closePanel());
  }

  private resetTransfer(): void {
    this.transferRequestId = '';
    this.transferForm = { sourceWalletId: '', destinationWalletId: '', amount: null, description: '', date: '', notes: '' };
  }

  createTransfer(): void {
    const f = this.transferForm;
    if (!f.sourceWalletId || !f.destinationWalletId || f.sourceWalletId === f.destinationWalletId || !this.validAmount(f.amount)) {
      return this.invalid('Selecione carteiras diferentes e informe um valor positivo.');
    }
    if (this.loading() || this.needsRefresh()) return;
    if (!this.transferRequestId) {
      if (!globalThis.crypto?.randomUUID) return this.invalid('Use uma conexão segura para registrar a transferência.');
      this.transferRequestId = globalThis.crypto.randomUUID();
    }
    const requestId = this.transferRequestId;
    void this.mutate(() => this.post('transactions/transfers', { ...f, date: f.date || null, requestId }),
      'Transferência registrada. O saldo total não mudou.', () => {
        this.resetTransfer();
        this.closePanel();
      });
  }

  startNewTransfer(): void {
    if (this.transferRequestId && !window.confirm('Confira o extrato antes de iniciar outra transferência. Uma tentativa anterior pode ter sido registrada. Continuar?')) return;
    this.resetTransfer();
    this.openPanel('transfer');
  }

  cancelTransfer(entry: StatementEntry): void {
    if (!entry.transferGroupId || ![8, 9].includes(entry.type)) return;
    if (!window.confirm('Cancelar a transferência nas duas carteiras?')) return;
    void this.mutate(() => firstValueFrom(this.http.delete('/api/transactions/transfers/' + entry.transferGroupId, this.authHeaders())),
      'Transferência cancelada.', () => this.closePanel());
  }

  createInvite(): void {
    if (this.coupleName.trim().length < 2) return this.invalid('Informe um nome para o casal.');
    void this.mutate(() => this.post<{ token: string; expiresAt: string; coupleId: string }>('couples/invite', { name: this.coupleName.trim() }), 'Convite criado. Compartilhe o código somente com seu parceiro.', data => {
      this.invitation.set(data);
      this.coupleName = '';
    });
  }

  acceptInvite(): void {
    const token = this.inviteInput.trim();
    if (!/^[a-f0-9]{64}$/i.test(token)) return this.invalid('Informe um código de convite válido.');
    void this.mutate(() => this.post('couples/accept', { token }), 'Contas vinculadas.', () => {
      this.inviteInput = '';
    });
  }

  cancelInvite(): void {
    if (!window.confirm('Cancelar este convite?')) return;
    const id = this.couple()?.coupleId;
    if (!id) return this.invalid('Atualize o vínculo.');
    void this.mutate(() => this.post('couples/cancel?coupleId=' + encodeURIComponent(id)), 'Convite cancelado.', () => this.invitation.set(null));
  }

  endCouple(): void {
    const id = this.couple()?.coupleId;
    if (!id || this.loading() || this.needsRefresh()) return;
    if (!window.confirm('Encerrar o vínculo para os dois integrantes? O compartilhamento será desativado e cada pessoa poderá criar outro vínculo. Os empréstimos e saldos existentes serão preservados.')) return;
    this.clearCoupleSummary();
    void this.mutate(() => this.post('couples/' + encodeURIComponent(id) + '/end'), 'Vínculo encerrado. Você pode criar ou aceitar outro convite.', () => {
      this.couple.set(null);
      this.privacy = { shareBalance: false, shareIncome: false, shareExpenses: false };
      this.invitation.set(null);
      this.inviteInput = '';
      this.coupleName = '';
      this.loanDraftCoupleId = '';
      this.loanRequestId = '';
      this.loanForm = { description: '', notes: '', dueDate: '', sourceWalletId: '', items: [{ description: '', amount: null }] };
      this.clearCoupleSummary();
    });
  }

  savePrivacy(): void {
    const id = this.couple()?.coupleId;
    if (!id) return this.invalid('Atualize o vínculo.');
    void this.mutate(() => firstValueFrom(this.http.put('/api/couples/privacy', { ...this.privacy, coupleId: id }, this.authHeaders())), 'Preferências de privacidade salvas.');
  }

  addLoanItem(): void {
    if (this.loanForm.items.length < 50) this.loanForm.items.push({ description: '', amount: null });
  }

  removeLoanItem(index: number): void {
    if (this.loanForm.items.length > 1) this.loanForm.items.splice(index, 1);
  }

  createLoan(): void {
    const f = this.loanForm;
    if (!this.loanDraftCoupleId || !this.couple()?.isLinked || this.loanDraftCoupleId !== this.couple()?.coupleId) return this.invalid('O vínculo mudou. Abra um novo empréstimo.');
    if (!f.description.trim() || !f.items.length || f.items.some(i => !i.description.trim() || !this.validAmount(i.amount))) return this.invalid('Informe a descrição e valores positivos para todos os itens.');
    if (!f.sourceWalletId) return this.invalid('Selecione a origem do dinheiro ou somente registrar a dívida.');
    if (this.loading() || this.needsRefresh()) return;
    if (!this.loanRequestId) {
      if (!globalThis.crypto?.randomUUID) return this.invalid('Use uma conexão segura.');
      this.loanRequestId = globalThis.crypto.randomUUID();
    }
    const sourceWalletId = f.sourceWalletId === 'none' ? null : f.sourceWalletId;
    if (sourceWalletId && !window.confirm('Confirmar que o dinheiro realmente saiu da carteira e ainda não foi registrado?')) return;
    void this.mutate(() => this.post('loans', { ...f, dueDate: f.dueDate || null, sourceWalletId, requestId: this.loanRequestId, expectedCoupleId: this.loanDraftCoupleId }), 'Empréstimo enviado para confirmação.', () => {
      this.loanRequestId = '';
      this.loanForm = { description: '', notes: '', dueDate: '', sourceWalletId: '', items: [{ description: '', amount: null }] };
      this.loanView = 'pending';
      this.loanScope = 'current';
      this.closePanel();
    });
  }

  startConfirmLoan(loan: Loan): void {
    this.confirmingLoanId = loan.id;
    this.confirmWalletId = '';
  }

  confirmLoan(loan: Loan): void {
    if (this.confirmingLoanId !== loan.id || !this.confirmWalletId) return this.invalid('Escolha a forma de confirmação.');
    const walletId = this.confirmWalletId === 'none' ? null : this.confirmWalletId;
    if (!window.confirm(walletId ? 'Confirmar que recebeu todo o dinheiro deste empréstimo nesta carteira e ainda não o registrou?' : 'Confirmar a dívida sem movimentar a carteira?')) return;
    void this.mutate(() => this.post('loans/' + loan.id + '/confirm', { walletId }),
      'Empréstimo confirmado.', () => {
        this.confirmingLoanId = '';
        this.confirmWalletId = '';
        this.loanView = 'active';
      });
  }

  loanAction(loan: Loan, action: 'confirm' | 'reject' | 'cancel'): void {
    const label = { confirm: 'Confirmar a dívida', reject: 'Rejeitar a dívida', cancel: 'Cancelar o empréstimo' }[action];
    if (!window.confirm(label + '?' + (action === 'confirm' ? '' : ' Se houve saída de dinheiro, o lançamento de caixa continua registrado até uma correção explícita.'))) return;
    void this.mutate(() => this.post('loans/' + loan.id + '/' + action), 'Empréstimo atualizado.');
  }

  startEvent(loan: Loan, item: LoanItem, kind: 'repayment' | 'forgive'): void {
    this.eventForm = { loanId: loan.id, itemId: item.id, kind, amount: null, description: '', limit: item.outstandingAmount, walletId: '', expectedUpdatedAt: loan.updatedAt };
  }

  saveEvent(): void {
    const f = this.eventForm;
    if (!f || !this.validAmount(f.amount) || f.amount > f.limit) return this.invalid('Informe um valor positivo que não exceda o saldo do item.');
    if (f.kind === 'repayment' && !f.walletId) return this.invalid('Escolha a carteira de recebimento ou somente baixar a dívida.');
    if (!window.confirm(f.kind === 'forgive' ? 'Confirmar o perdão deste valor?' : 'Confirmar a devolução? Só selecione carteira se o dinheiro realmente entrou e ainda não foi registrado.')) return;
    void this.mutate(() => this.post('loans/' + f.loanId + '/items/' + f.itemId + '/' + f.kind, {
      amount: f.amount, description: f.description, expectedUpdatedAt: f.expectedUpdatedAt,
      walletId: f.kind === 'repayment' && f.walletId !== 'none' ? f.walletId : null
    }), f.kind === 'forgive' ? 'Perdão registrado.' : 'Devolução registrada.', () => this.eventForm = null);
  }

  loanStatus(status: string): string {
    const labels: Record<string, string> = {
      PendingConfirmation: 'Aguardando confirmação',
      Open: 'Em aberto',
      PartiallySettled: 'Parcialmente quitado',
      Settled: 'Quitado',
      Rejected: 'Rejeitado',
      Cancelled: 'Cancelado'
    };

    return labels[status] ?? status;
  }

  transactionSign(type: number): string {
    if ([1, 5, 7, 9, 11].includes(type)) return '+';
    if ([2, 4, 6, 8, 10, 12].includes(type)) return '-';
    return '';
  }
}