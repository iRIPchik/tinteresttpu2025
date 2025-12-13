using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TInterestAPI.Data;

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

    // ──────────────────────────────────────────────────────────────
    // Лайк/анлайк пользователя
    // ──────────────────────────────────────────────────────────────
    [HttpPost("{userId}")]
    public async Task<IActionResult> ToggleLike(string userId)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser == null) return Unauthorized();

        if (currentUser.Id == userId)
            return BadRequest("Нельзя лайкнуть себя");

        var pairKey = string.CompareOrdinal(currentUser.Id, userId) < 0
    ? $"{currentUser.Id}_{userId}"
    : $"{userId}_{currentUser.Id}";

        // Проверяем, есть ли лайк от currentUser к userId
        var existingLike = await _context.Likes
            .FirstOrDefaultAsync(l => l.FromUserId == currentUser.Id && l.ToUserId == userId);

        if (existingLike != null)
        {
            // Убираем лайк
            _context.Likes.Remove(existingLike);

            // Проверяем, есть ли дружба
            var friendship = await _context.Friendships
    .FirstOrDefaultAsync(f => f.PairKey == pairKey);


            if (friendship != null)
                _context.Friendships.Remove(friendship);

            // Проверяем, есть ли взаимный лайк после удаления
            var isMutual = await _context.Likes
                .AnyAsync(l => l.FromUserId == userId && l.ToUserId == currentUser.Id);

            await _context.SaveChangesAsync();
            return Ok(new { liked = false, isMutual });
        }

        // Если лайка не было — добавляем
        _context.Likes.Add(new Like
        {
            FromUserId = currentUser.Id,
            ToUserId = userId,
            CreatedAt = DateTime.UtcNow
        });

        // Проверяем взаимный лайк
        var isMutualNew = await _context.Likes
            .AnyAsync(l => l.FromUserId == userId && l.ToUserId == currentUser.Id);

        if (isMutualNew)
        {
            // Проверяем, есть ли уже запись дружбы
            var exists = await _context.Friendships.AnyAsync(f => f.PairKey == pairKey);

            if (!exists)
            {
                _context.Friendships.Add(new Friendship
                {
                    UserId1 = currentUser.Id,
                    UserId2 = userId,
                    PairKey = pairKey,
                    BecameFriendsAt = DateTime.UtcNow
                });
            }
        }

        await _context.SaveChangesAsync();
        return Ok(new { liked = true, isMutual = isMutualNew });
    }


    // ──────────────────────────────────────────────────────────────
    // Список пользователей, которых лайкнул текущий
    // ──────────────────────────────────────────────────────────────
    [HttpGet("liked-by-me")]
    public async Task<IActionResult> GetLikedByMe()
    {
        var currentUser = await _userManager.GetUserAsync(User);

        var users = await _context.Likes
            .Where(l => l.FromUserId == currentUser.Id)
            .Select(l => new
            {
                l.ToUser.Id,
                l.ToUser.Nickname,
                l.ToUser.FirstName,
                l.ToUser.Bio,
                AvatarUrl = l.ToUser.AvatarUrl ?? "/avatars/default-avatar.jpg",
                LikedAt = l.CreatedAt
            })
            .ToListAsync();

        return Ok(users);
    }

    // ──────────────────────────────────────────────────────────────
    // Список пользователей, которые лайкнули текущего
    // ──────────────────────────────────────────────────────────────
    [HttpGet("likes-me")]
    public async Task<IActionResult> GetLikesMe()
    {
        var currentUser = await _userManager.GetUserAsync(User);

        var users = await _context.Likes
            .Where(l => l.ToUserId == currentUser.Id)
            .Select(l => new
            {
                l.FromUser.Id,
                l.FromUser.Nickname,
                l.FromUser.FirstName,
                l.FromUser.Bio,
                AvatarUrl = l.FromUser.AvatarUrl ?? "/avatars/default-avatar.jpg",
                LikedAt = l.CreatedAt
            })
            .ToListAsync();

        return Ok(users);
    }

    // ──────────────────────────────────────────────────────────────
    // Список пользователей с взаимными лайками
    // ──────────────────────────────────────────────────────────────
    // ──────────────────────────────────────────────────────────────
    // Список пользователей с взаимными лайками (оптимизированный join)
    // ──────────────────────────────────────────────────────────────
    [HttpGet("mutual-likes")]
    public async Task<IActionResult> GetMutualLikes()
    {
        var currentUser = await _userManager.GetUserAsync(User);

        // Получаем взаимные лайки напрямую через join
        var mutualUsers = await _context.Likes
            .Where(l1 => l1.FromUserId == currentUser.Id)
            .Join(
                _context.Likes,
                l1 => l1.ToUserId,
                l2 => l2.FromUserId,
                (l1, l2) => new { l1, l2 }
            )
            .Where(x => x.l2.ToUserId == currentUser.Id)
        // ✅ join с Friendship (дружба может быть записана в любом порядке)
        .Join(
            _context.Friendships,
            x => 1,
            f => 1,
            (x, f) => new { x.l1, x.l2, f }
        )
        .Where(t =>
            (t.f.UserId1 == currentUser.Id && t.f.UserId2 == t.l1.ToUserId) ||
            (t.f.UserId2 == currentUser.Id && t.f.UserId1 == t.l1.ToUserId)
        )
            .Select(t => new
        {
            t.l1.ToUser.Id,
            t.l1.ToUser.Nickname,
            t.l1.ToUser.FirstName,
            t.l1.ToUser.Bio,
            AvatarUrl = t.l1.ToUser.AvatarUrl ?? "/avatars/default-avatar.jpg",

            LikedAtByMe = t.l1.CreatedAt,
            LikedAtByThem = t.l2.CreatedAt,

            BecameFriendsAt = t.f.BecameFriendsAt // ✅ дата начала дружбы
        })
            .ToListAsync();

        return Ok(mutualUsers);
    }

}
