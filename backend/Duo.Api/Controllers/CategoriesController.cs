using Duo.Api.Contracts.Finance;
using Duo.Api.Helpers;
using Duo.Domain.Entities;
using Duo.Domain.Enums;
using Duo.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Duo.Api.Controllers;

[ApiController]
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
[Route("api/categories")]
public class CategoriesController : ControllerBase
{
    private readonly DuoDbContext _context;

    public CategoriesController(DuoDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<IActionResult> Get()
    {
        var userId = await CurrentUser
            .GetActiveUserIdAsync(User, _context);

        if (userId == null)
            return Unauthorized();

        var categories = await _context.Categories
            .AsNoTracking()
            .Where(x =>
                x.IsActive &&
                (x.UserId == userId.Value ||
                (x.IsDefault && x.UserId == null)))
            .OrderBy(x => x.Type)
            .ThenBy(x => x.Name)
            .Select(x => new
            {
                x.Id,
                x.Name,
                x.Type,
                x.Icon,
                x.Color,
                x.IsDefault
            })
            .ToListAsync();

        return Ok(categories);
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        CreateCategoryRequest request)
    {
        var userId = await CurrentUser
            .GetActiveUserIdAsync(User, _context);

        if (userId == null)
            return Unauthorized();

        if (request.Type != TransactionType.Income &&
            request.Type != TransactionType.Expense)
        {
            return BadRequest(new
            {
                message = "Tipo de categoria invalido."
            });
        }

        if (string.IsNullOrWhiteSpace(request.Name))
            return BadRequest(new
            {
                message = "Informe o nome da categoria."
            });

        var category = new Category
        {
            UserId = userId.Value,
            Name = request.Name.Trim(),
            Type = request.Type,
            Icon = request.Icon,
            Color = request.Color,
            IsDefault = false,
            IsActive = true
        };

        _context.Categories.Add(category);

        await _context.SaveChangesAsync();

        return StatusCode(201, new
        {
            category.Id,
            category.Name,
            category.Type,
            category.Icon,
            category.Color
        });
    }
}

