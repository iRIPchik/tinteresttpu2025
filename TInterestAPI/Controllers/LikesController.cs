using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Supabase.Gotrue;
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

        var rawUsers = await _context.Likes
            .Where(l => l.FromUserId == currentUser.Id)
            .Select(l => new
            {
                l.ToUser.Id,
                l.ToUser.Nickname,
                l.ToUser.FirstName,
                l.ToUser.LastName,
                l.ToUser.Bio,
                l.ToUser.City,
                l.ToUser.JobTitle,
                l.ToUser.BirthDate,
                AvatarUrl = l.ToUser.AvatarUrl ?? "/avatars/default-avatar.jpg",
                LikedAt = l.CreatedAt
            })
            .ToListAsync();

        var users = rawUsers
            .Select(u => new
            {
                u.Id,
                u.Nickname,
                u.FirstName,
                u.LastName,
                u.Bio,
                u.City,
                u.JobTitle,
                Age = CalculateAge(u.BirthDate),
                u.AvatarUrl,
                u.LikedAt
            })
            .ToList();

        return Ok(users);
    }

    // ──────────────────────────────────────────────────────────────
    // Список пользователей, которые лайкнули текущего
    // ──────────────────────────────────────────────────────────────
    [HttpGet("likes-me")]
    public async Task<IActionResult> GetLikesMe()
    {
        var currentUser = await _userManager.GetUserAsync(User);

        var rawUsers = await _context.Likes
            .Where(l => l.ToUserId == currentUser.Id)
            .Select(l => new
            {
                l.FromUser.Id,
                l.FromUser.Nickname,
                l.FromUser.FirstName,
                l.FromUser.LastName,
                l.FromUser.Bio,
                l.FromUser.City,
                l.FromUser.JobTitle,
                l.FromUser.BirthDate,
                AvatarUrl = l.FromUser.AvatarUrl ?? "/avatars/default-avatar.jpg",
                LikedAt = l.CreatedAt
            })
            .ToListAsync();

        var users = rawUsers
            .Select(u => new
            {
                u.Id,
                u.Nickname,
                u.FirstName,
                u.LastName,
                u.Bio,
                u.City,
                u.JobTitle,
                Age = CalculateAge(u.BirthDate),
                u.AvatarUrl,
                u.LikedAt
            })
            .ToList();

        return Ok(users);
    }

    // ──────────────────────────────────────────────────────────────
    // Список пользователей с взаимными лайками
    // ──────────────────────────────────────────────────────────────
    // ──────────────────────────────────────────────────────────────
    // Список пользователей с взаимными лайками (оптимизированный join)
    // ──────────────────────────────────────────────────────────────

    // ──────────────────────────────────────────────────────────────
    // Друзья (mutual-likes) — ТЕПЕРЬ ИЗ Friendship + фильтры
    // ──────────────────────────────────────────────────────────────
    [HttpGet("mutual-likes")]
    public async Task<IActionResult> GetMutualLikes(
        [FromQuery] int count = 20,

        // фильтры
        [FromQuery] string? city = null,
        [FromQuery] int? minAge = null,
        [FromQuery] int? maxAge = null,
        [FromQuery] string? jobTitle = null,
        [FromQuery] string? hobbies = null, // ids для Q1: 101..108, например "101,104"
        [FromQuery] string? q = null        // поиск по FirstName/LastName или Nickname если начинается с "@"
    )
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser == null) return Unauthorized();

        count = Math.Clamp(count, 1, 100);

        // Нормализация поиска
        var qNorm = string.IsNullOrWhiteSpace(q) ? null : q.Trim();
        if (!string.IsNullOrWhiteSpace(qNorm) && qNorm == "@")
            return BadRequest("Введите никнейм после @");

        // Возраст -> границы BirthDate (DateOnly)
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        DateOnly? minBirthDate = null; // BirthDate >= minBirthDate (не старше maxAge)
        DateOnly? maxBirthDate = null; // BirthDate <= maxBirthDate (не младше minAge)

        if (minAge.HasValue)
            maxBirthDate = today.AddYears(-minAge.Value); // BirthDate <= this

        if (maxAge.HasValue)
            minBirthDate = today.AddYears(-(maxAge.Value + 1)).AddDays(1); // BirthDate >= this

        // Хобби (Q1)
        var hobbyIds = ParseIntList(hobbies);
        var hobbyArr = hobbyIds.Count > 0 ? hobbyIds.ToArray() : Array.Empty<int>();

        // 1) Берём пары дружбы и вычисляем FriendId "на лету"
        var friendsBase = _context.Friendships
            .AsNoTracking()
            .Where(f => f.UserId1 == currentUser.Id || f.UserId2 == currentUser.Id)
            .Select(f => new
            {
                FriendId = (f.UserId1 == currentUser.Id) ? f.UserId2 : f.UserId1,
                f.BecameFriendsAt
            });

        // 2) Джойним на пользователей
        var queryable = friendsBase
            .Join(
                _context.Users.AsNoTracking(),
                f => f.FriendId,
                u => u.Id,
                (f, u) => new
                {
                    f.BecameFriendsAt,
                    User = u
                }
            )
            // Только прошедшие анкету (если нужно — убери это условие)
            .Where(x => x.User.IsOnboardingCompleted);

        // 3) Фильтры
        if (!string.IsNullOrWhiteSpace(city))
        {
            var c = city.Trim();
            queryable = queryable.Where(x =>
                x.User.City != null && EF.Functions.ILike(x.User.City, $"%{c}%"));
        }

        if (!string.IsNullOrWhiteSpace(jobTitle))
        {
            var jt = jobTitle.Trim();
            queryable = queryable.Where(x =>
                x.User.JobTitle != null && EF.Functions.ILike(x.User.JobTitle, $"%{jt}%"));
        }

        if (minBirthDate.HasValue)
        {
            var minBd = minBirthDate.Value;
            queryable = queryable.Where(x =>
                x.User.BirthDate != null && x.User.BirthDate.Value >= minBd);
        }

        if (maxBirthDate.HasValue)
        {
            var maxBd = maxBirthDate.Value;
            queryable = queryable.Where(x =>
                x.User.BirthDate != null && x.User.BirthDate.Value <= maxBd);
        }

        // Поиск q:
        // - если начинается с '@' => Nickname
        // - иначе => FirstName или LastName
        if (!string.IsNullOrWhiteSpace(qNorm))
        {
            if (qNorm.StartsWith("@"))
            {
                queryable = queryable.Where(x =>
                    x.User.Nickname != null && EF.Functions.ILike(x.User.Nickname, $"%{qNorm}%"));
            }
            else
            {
                queryable = queryable.Where(x =>
                    (x.User.FirstName != null && EF.Functions.ILike(x.User.FirstName, $"%{qNorm}%"))
                    || (x.User.LastName != null && EF.Functions.ILike(x.User.LastName, $"%{qNorm}%")));
            }
        }

        // hobbies filter (Q1): OnboardingAnswers.QuestionId = 1, SelectedOptionIds && hobbyArr
        if (hobbyArr.Length > 0)
        {
            queryable = queryable.Where(x =>
                _context.OnboardingAnswers.Any(oa =>
                    oa.UserId == x.User.Id
                    && oa.QuestionId == 1
                    && oa.SelectedOptionIds != null
                    && oa.SelectedOptionIds.Any(id => hobbyArr.Contains(id))
                )
            );
        }


        // 4) total после ВСЕХ фильтров
        var total = await queryable.CountAsync();

        // 5) Берём нужное количество карточек (если друзей меньше count — вернутся все)
        var rawItems = await queryable
            .OrderByDescending(x => x.BecameFriendsAt)
            .Take(count)
            .Select(x => new
            {
                x.User.Id,
                x.User.Nickname,
                x.User.FirstName,
                x.User.LastName,
                x.User.Bio,
                x.User.City,
                x.User.JobTitle,
                x.User.BirthDate,
                AvatarUrl = x.User.AvatarUrl ?? "/avatars/default-avatar.jpg",
                x.BecameFriendsAt
            })
            .ToListAsync();

        // 6) Возраст считаем в C# (DateOnly)
        var items = rawItems.Select(x => new
        {
            x.Id,
            x.Nickname,
            x.FirstName,
            x.LastName,
            x.Bio,
            x.City,
            x.JobTitle,
            Age = CalculateAge(x.BirthDate),
            x.AvatarUrl,
            x.BecameFriendsAt
        });

        return Ok(new
        {
            items,
            total
        });
    }

    private static int? CalculateAge(DateOnly? birthDate)
    {
        if (!birthDate.HasValue) return null;

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var b = birthDate.Value;

        var age = today.Year - b.Year;
        if (b.Month > today.Month || (b.Month == today.Month && b.Day > today.Day))
            age--;

        return age;
    }

    private static List<int> ParseIntList(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return new List<int>();

        return raw
            .Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(s => s.Trim())
            .Where(s => int.TryParse(s, out _))
            .Select(int.Parse)
            .Distinct()
            .ToList();
    }
}

