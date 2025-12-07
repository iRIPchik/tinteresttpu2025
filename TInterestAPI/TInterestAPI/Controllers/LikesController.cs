using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using TInterestAPI.Data;

//
// Контроллер для работы с лайками между пользователями.
// 
[Route("api/[controller]")]
[ApiController]
[Authorize]
public class LikesController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly AppDbContext _context;

    public LikesController(UserManager<ApplicationUser> um, AppDbContext ctx)
    {
        _userManager = um;
        _context = ctx;
    }

    //
    // Поставить лайк другому пользователю.
    // 
    [HttpPost("{userId}")]
    public async Task<IActionResult> Like(string userId)
    {
        var currentUser = await _userManager.GetUserAsync(User);

        // Защита от самолайка
        if (currentUser.Id == userId)
            return BadRequest("Нельзя лайкнуть себя");

        // Проверка, есть ли уже лайк
        var existing = await _context.Likes
            .AnyAsync(l => l.FromUserId == currentUser.Id && l.ToUserId == userId);
        if (existing) return Ok("Уже лайкнуто");

        // Добавление лайка
        _context.Likes.Add(new Like
        {
            FromUserId = currentUser.Id,
            ToUserId = userId
        });
        await _context.SaveChangesAsync();

        // Проверка взаимного лайка
        var isMutual = await _context.Likes
            .AnyAsync(l => l.FromUserId == userId && l.ToUserId == currentUser.Id);

        return Ok(new { liked = true, isMutual });
    }

    //
    // Убрать лайк с пользователя.
    // 
    [HttpDelete("{userId}")]
    public async Task<IActionResult> Unlike(string userId)
    {
        var currentUser = await _userManager.GetUserAsync(User);

        var like = await _context.Likes
            .FirstOrDefaultAsync(l => l.FromUserId == currentUser.Id && l.ToUserId == userId);

        if (like == null) return NotFound();

        _context.Likes.Remove(like);
        await _context.SaveChangesAsync();

        return Ok("Лайк убран");
    }

    //
    // Получить список пользователей, которых лайкнул текущий пользователь.
    // 
    [HttpGet("mine")]
    public async Task<IActionResult> GetMyLikes()
    {
        var currentUser = await _userManager.GetUserAsync(User);

        var likes = await _context.Likes
            .Where(l => l.FromUserId == currentUser.Id)
            .Select(l => l.ToUserId)
            .ToListAsync();

        return Ok(likes);
    }

    //
    // Получить список пользователей, которые лайкнули текущего пользователя.
    // 
    [HttpGet("me")]
    public async Task<IActionResult> GetWhoLikesMe()
    {
        var currentUser = await _userManager.GetUserAsync(User);

        var likes = await _context.Likes
            .Where(l => l.ToUserId == currentUser.Id)
            .Select(l => new
            {
                userId = l.FromUser.Id,
                l.FromUser.Nickname,
                l.FromUser.FirstName,
                l.FromUser.Bio,
                AvatarUrl = l.FromUser.AvatarUrl ?? "/avatars/default-avatar.jpg"
            })
            .ToListAsync();

        return Ok(likes);
    }
}
