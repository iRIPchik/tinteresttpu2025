using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Supabase.Gotrue;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using TInterestAPI.Data;

[Route("api/[controller]")]
[ApiController]
[Authorize]
public class LikesController : ControllerBase
{
    private const string InternalApiKeyHeader = "X-Internal-Api-Key";
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly AppDbContext _context;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<LikesController> _logger;

    public LikesController(
        UserManager<ApplicationUser> um,
        AppDbContext ctx,
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        ILogger<LikesController> logger)
    {
        _userManager = um;
        _context = ctx;
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> GetLikes(
        [FromQuery] string variant = "likes-me",
        [FromQuery] int count = 20,
        [FromQuery] string? cursor = null)
    {
        var normalized = (variant ?? string.Empty).Trim().ToLowerInvariant();

        return normalized switch
        {
            "mine" or "my" or "liked-by-me" => await GetLikedByMe(count, cursor),
            "me" or "likes-me" or "incoming" => await GetLikesMe(count, cursor),
            "mutual" or "mutual-likes" => await GetMutualLikes(count, cursor: cursor),
            _ => BadRequest("variant должен быть mine, me или mutual")
        };
    }

    // ──────────────────────────────────────────────────────────────
    // Лайк/анлайк пользователя
    // ──────────────────────────────────────────────────────────────
    [HttpPost("like/{userId}")]
    public async Task<IActionResult> ToggleLike(string userId)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser == null) return Unauthorized();

        var targetId = userId?.Trim();
        if (string.IsNullOrWhiteSpace(targetId))
            return BadRequest("userId обязателен");

        if (currentUser.Id == targetId)
            return BadRequest("Нельзя лайкнуть себя");

        var pairKey = BuildPairKey(currentUser.Id, targetId);

        // Проверяем, есть ли лайк от currentUser к userId
        var existingLike = await _context.Likes
            .FirstOrDefaultAsync(l =>
                l.FromUserId == currentUser.Id &&
                l.ToUserId == targetId &&
                !l.IsDislike);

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
                .AnyAsync(l =>
                    l.FromUserId == targetId &&
                    l.ToUserId == currentUser.Id &&
                    !l.IsDislike);

            await _context.SaveChangesAsync();
            return Ok(new { liked = false, isMutual });
        }

        if (await IsBlockedAsync(currentUser.Id, targetId))
            return BadRequest("Пользователь недоступен");

        var existingDislike = await _context.Likes
            .FirstOrDefaultAsync(l =>
                l.FromUserId == currentUser.Id &&
                l.ToUserId == targetId &&
                l.IsDislike);

        if (existingDislike != null)
            _context.Likes.Remove(existingDislike);

        // Если лайка не было - добавляем
        var likeCreatedAt = DateTime.UtcNow;
        _context.Likes.Add(new Like
        {
            FromUserId = currentUser.Id,
            ToUserId = targetId,
            CreatedAt = likeCreatedAt,
            IsDislike = false
        });

        // Проверяем взаимный лайк
        var isMutualNew = await _context.Likes
            .AnyAsync(l =>
                l.FromUserId == targetId &&
                l.ToUserId == currentUser.Id &&
                !l.IsDislike);

        if (isMutualNew)
        {
            // Проверяем, есть ли уже запись дружбы
            var exists = await _context.Friendships.AnyAsync(f => f.PairKey == pairKey);

            if (!exists)
            {
                _context.Friendships.Add(new Friendship
                {
                    UserId1 = currentUser.Id,
                    UserId2 = targetId,
                    PairKey = pairKey,
                    BecameFriendsAt = DateTime.UtcNow
                });
            }
        }

        await _context.SaveChangesAsync();

        await SendNotificationAsync(
            targetId,
            "like_changed",
            new
            {
                fromUserId = currentUser.Id,
                fromNickname = currentUser.Nickname,
                fromFirstName = currentUser.FirstName,
                fromLastName = currentUser.LastName,
                occurredAt = likeCreatedAt
            },
            $"like:{currentUser.Id}:{targetId}:{likeCreatedAt.Ticks}");

        if (isMutualNew)
        {
            var targetUser = await _userManager.FindByIdAsync(targetId);
            var mutualAt = DateTime.UtcNow;

            await SendNotificationAsync(
                currentUser.Id,
                "mutual_like",
                new
                {
                    fromUserId = targetId,
                    fromNickname = targetUser?.Nickname,
                    fromFirstName = targetUser?.FirstName,
                    fromLastName = targetUser?.LastName,
                    occurredAt = mutualAt
                },
                $"mutual:{pairKey}:{mutualAt.Ticks}:{currentUser.Id}");

            await SendNotificationAsync(
                targetId,
                "mutual_like",
                new
                {
                    fromUserId = currentUser.Id,
                    fromNickname = currentUser.Nickname,
                    fromFirstName = currentUser.FirstName,
                    fromLastName = currentUser.LastName,
                    occurredAt = mutualAt
                },
                $"mutual:{pairKey}:{mutualAt.Ticks}:{targetId}");

            await CreateConversationAsync(currentUser.Id, targetId, $"conversation:{pairKey}");
        }

        return Ok(new { liked = true, isMutual = isMutualNew });
    }

    [HttpGet("reaction/{userId}")]
    public async Task<IActionResult> GetReaction(string userId)
    {
        var current = await _userManager.GetUserAsync(User);
        if (current == null) return Unauthorized();
        if (string.IsNullOrWhiteSpace(userId) || userId == current.Id) return BadRequest();
        if (await IsBlockedAsync(current.Id, userId)) return NotFound();
        var reaction = await _context.Likes.AsNoTracking()
            .FirstOrDefaultAsync(l => l.FromUserId == current.Id && l.ToUserId == userId);
        var state = reaction == null ? "none" : reaction.IsDislike ? "dislike" : "like";
        var isMutual = state == "like" && await _context.Likes.AnyAsync(l =>
            l.FromUserId == userId && l.ToUserId == current.Id && !l.IsDislike);
        return Ok(new { state, liked = state == "like", disliked = state == "dislike", isMutual });
    }

    [HttpPut("reaction/{userId}")]
    public async Task<IActionResult> SetReaction(
        string userId,
        [FromBody] SetReactionRequest request)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser == null) return Unauthorized();

        var targetId = userId?.Trim();
        if (string.IsNullOrWhiteSpace(targetId))
            return BadRequest("userId обязателен");

        if (currentUser.Id == targetId)
            return BadRequest("Нельзя изменить реакцию на себя");

        var state = request?.State?.Trim().ToLowerInvariant();
        if (state is not ("like" or "dislike" or "none"))
            return BadRequest(new
            {
                error = "state must be one of: like, dislike, none"
            });

        if (state is "like" or "dislike" &&
            await IsBlockedAsync(currentUser.Id, targetId))
            return BadRequest("Пользователь недоступен");

        var existing = await _context.Likes
            .FirstOrDefaultAsync(l =>
                l.FromUserId == currentUser.Id &&
                l.ToUserId == targetId);

        var currentState = existing == null
            ? "none"
            : existing.IsDislike ? "dislike" : "like";

        if (currentState == state)
        {
            var isMutual = state == "like" && await _context.Likes.AnyAsync(l =>
                l.FromUserId == targetId &&
                l.ToUserId == currentUser.Id &&
                !l.IsDislike);

            return Ok(new
            {
                state,
                liked = state == "like",
                disliked = state == "dislike",
                isMutual
            });
        }

        var pairKey = BuildPairKey(currentUser.Id, targetId);
        var friendship = await _context.Friendships
            .FirstOrDefaultAsync(f => f.PairKey == pairKey);

        if (existing != null)
            _context.Likes.Remove(existing);

        if (friendship != null && state != "like")
            _context.Friendships.Remove(friendship);

        var likeCreatedAt = DateTime.UtcNow;
        if (state is "like" or "dislike")
        {
            _context.Likes.Add(new Like
            {
                FromUserId = currentUser.Id,
                ToUserId = targetId,
                CreatedAt = likeCreatedAt,
                IsDislike = state == "dislike"
            });
        }

        await _context.SaveChangesAsync();

        var isMutualNew = state == "like" && await _context.Likes.AnyAsync(l =>
            l.FromUserId == targetId &&
            l.ToUserId == currentUser.Id &&
            !l.IsDislike);

        if (state == "like" && isMutualNew)
        {
            var friendshipExists = await _context.Friendships
                .AnyAsync(f => f.PairKey == pairKey);

            if (!friendshipExists)
            {
                _context.Friendships.Add(new Friendship
                {
                    UserId1 = currentUser.Id,
                    UserId2 = targetId,
                    PairKey = pairKey,
                    BecameFriendsAt = DateTime.UtcNow
                });
                await _context.SaveChangesAsync();
            }
        }

        if (state == "like")
        {
            await SendNotificationAsync(
                targetId,
                "like_changed",
                new
                {
                    fromUserId = currentUser.Id,
                    fromNickname = currentUser.Nickname,
                    fromFirstName = currentUser.FirstName,
                    fromLastName = currentUser.LastName,
                    occurredAt = likeCreatedAt
                },
                $"like:{currentUser.Id}:{targetId}:{likeCreatedAt.Ticks}");

            if (isMutualNew)
            {
                var targetUser = await _userManager.FindByIdAsync(targetId);
                var mutualAt = DateTime.UtcNow;

                await SendNotificationAsync(
                    currentUser.Id,
                    "mutual_like",
                    new
                    {
                        fromUserId = targetId,
                        fromNickname = targetUser?.Nickname,
                        fromFirstName = targetUser?.FirstName,
                        fromLastName = targetUser?.LastName,
                        occurredAt = mutualAt
                    },
                    $"mutual:{pairKey}:{mutualAt.Ticks}:{currentUser.Id}");

                await SendNotificationAsync(
                    targetId,
                    "mutual_like",
                    new
                    {
                        fromUserId = currentUser.Id,
                        fromNickname = currentUser.Nickname,
                        fromFirstName = currentUser.FirstName,
                        fromLastName = currentUser.LastName,
                        occurredAt = mutualAt
                    },
                    $"mutual:{pairKey}:{mutualAt.Ticks}:{targetId}");

                await CreateConversationAsync(
                    currentUser.Id,
                    targetId,
                    $"conversation:{pairKey}");
            }
        }

        return Ok(new
        {
            state,
            liked = state == "like",
            disliked = state == "dislike",
            isMutual = isMutualNew
        });
    }

    [HttpPost("dislike/{userId}")]
    public async Task<IActionResult> ToggleDislike(string userId)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser == null) return Unauthorized();

        var targetId = userId?.Trim();
        if (string.IsNullOrWhiteSpace(targetId))
            return BadRequest("userId обязателен");

        if (currentUser.Id == targetId)
            return BadRequest("Нельзя дизлайкнуть себя");

        var existingDislike = await _context.Likes
            .FirstOrDefaultAsync(l =>
                l.FromUserId == currentUser.Id &&
                l.ToUserId == targetId &&
                l.IsDislike);

        if (existingDislike != null)
        {
            _context.Likes.Remove(existingDislike);
            await _context.SaveChangesAsync();
            return Ok(new { disliked = false });
        }

        if (await IsBlockedAsync(currentUser.Id, targetId))
            return BadRequest("Пользователь недоступен");

        var existingLike = await _context.Likes
            .FirstOrDefaultAsync(l =>
                l.FromUserId == currentUser.Id &&
                l.ToUserId == targetId &&
                !l.IsDislike);

        if (existingLike != null)
        {
            _context.Likes.Remove(existingLike);

            var pairKey = BuildPairKey(currentUser.Id, targetId);
            var friendship = await _context.Friendships
                .FirstOrDefaultAsync(f => f.PairKey == pairKey);

            if (friendship != null)
                _context.Friendships.Remove(friendship);
        }

        _context.Likes.Add(new Like
        {
            FromUserId = currentUser.Id,
            ToUserId = targetId,
            CreatedAt = DateTime.UtcNow,
            IsDislike = true
        });

        await _context.SaveChangesAsync();
        return Ok(new { disliked = true });
    }

    [HttpPost("blacklist/{userId}")]
    public async Task<IActionResult> ToggleBlacklist(string userId)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser == null) return Unauthorized();

        var targetId = userId?.Trim();
        if (string.IsNullOrWhiteSpace(targetId))
            return BadRequest("userId обязателен");

        if (currentUser.Id == targetId)
            return BadRequest("Нельзя добавить себя в черный список");

        var existingBlock = await _context.UserBlocks
            .FirstOrDefaultAsync(b => b.BlockerId == currentUser.Id && b.BlockedId == targetId);

        if (existingBlock != null)
        {
            _context.UserBlocks.Remove(existingBlock);
            await _context.SaveChangesAsync();
            return Ok(new { blocked = false });
        }

        _context.UserBlocks.Add(new UserBlock
        {
            BlockerId = currentUser.Id,
            BlockedId = targetId,
            CreatedAt = DateTime.UtcNow
        });

        var likesToRemove = await _context.Likes
            .Where(l =>
                (l.FromUserId == currentUser.Id && l.ToUserId == targetId) ||
                (l.FromUserId == targetId && l.ToUserId == currentUser.Id))
            .ToListAsync();

        if (likesToRemove.Count > 0)
            _context.Likes.RemoveRange(likesToRemove);

        var pairKeyToRemove = BuildPairKey(currentUser.Id, targetId);
        var friendshipToRemove = await _context.Friendships
            .FirstOrDefaultAsync(f => f.PairKey == pairKeyToRemove);

        if (friendshipToRemove != null)
            _context.Friendships.Remove(friendshipToRemove);

        await _context.SaveChangesAsync();
        return Ok(new { blocked = true });
    }


    [HttpPost("sync-conversations")]
    public async Task<IActionResult> SyncConversations()
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser == null) return Unauthorized();

        // Find all mutual likes involving the current user
        var myLikes = await _context.Likes
            .Where(l => l.FromUserId == currentUser.Id && !l.IsDislike)
            .Select(l => l.ToUserId)
            .ToListAsync();

        if (!myLikes.Any())
            return Ok(new { synced = 0 });

        var mutualUserIds = await _context.Likes
            .Where(l => l.ToUserId == currentUser.Id && !l.IsDislike && myLikes.Contains(l.FromUserId))
            .Select(l => l.FromUserId)
            .ToListAsync();

        int syncedCount = 0;
        foreach (var otherId in mutualUserIds)
        {
            await CreateConversationAsync(currentUser.Id, otherId);
            syncedCount++;
        }

        return Ok(new { synced = syncedCount });
    }

    // ──────────────────────────────────────────────────────────────
    // Список пользователей, которых лайкнул текущий
    // ──────────────────────────────────────────────────────────────
    [HttpGet("liked-by-me")]
    public async Task<IActionResult> GetLikedByMe(
        [FromQuery] int count = 20,
        [FromQuery] string? cursor = null)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser == null) return Unauthorized();

        count = Math.Clamp(count, 1, 100);
        var blockedIds = GetBlockedUserIdsQuery(currentUser.Id);

        CursorDto? cur = null;
        if (!string.IsNullOrWhiteSpace(cursor))
        {
            try { cur = DecodeCursor(cursor); }
            catch { return BadRequest("Неверный курсор"); }
        }

        var query = _context.Likes
            .AsNoTracking()
            .Where(l => l.FromUserId == currentUser.Id && !l.IsDislike)
            .Where(l => !blockedIds.Contains(l.ToUserId));

        if (cur != null)
        {
            var curCreatedAt = cur.CreatedAt;
            var curId = cur.Id;
            query = query.Where(l =>
                l.CreatedAt < curCreatedAt ||
                (l.CreatedAt == curCreatedAt && l.Id < curId));
        }

        var rawUsers = await query
            .OrderByDescending(l => l.CreatedAt)
            .ThenByDescending(l => l.Id)
            .Take(count + 1)
            .Select(l => new
            {
                LikeId = l.Id,
                l.CreatedAt,
                l.ToUser.Id,
                l.ToUser.Nickname,
                l.ToUser.FirstName,
                l.ToUser.LastName,
                l.ToUser.Bio,
                l.ToUser.City,
                l.ToUser.JobTitle,
                l.ToUser.BirthDate,
                AvatarUrl = l.ToUser.AvatarUrl ?? "/avatars/default-avatar.jpg"
            })
            .ToListAsync();

        var hasMore = rawUsers.Count > count;
        if (hasMore)
            rawUsers = rawUsers.Take(count).ToList();

        var targetIds = rawUsers.Select(u => u.Id).ToList();
        var likedByMeIds = targetIds.Count == 0
            ? new List<string>()
            : await _context.Likes
                .AsNoTracking()
                .Where(l => l.FromUserId == currentUser.Id && !l.IsDislike && targetIds.Contains(l.ToUserId))
                .Select(l => l.ToUserId)
                .ToListAsync();

        var likedByMeSet = new HashSet<string>(likedByMeIds, StringComparer.Ordinal);

        string? nextCursor = null;
        if (hasMore && rawUsers.Count > 0)
        {
            var last = rawUsers.Last();
            nextCursor = EncodeCursor(new CursorDto
            {
                CreatedAt = last.CreatedAt,
                Id = last.LikeId
            });
        }

        var items = rawUsers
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
                isLikedByMe = likedByMeSet.Contains(u.Id),
                likedByMe = likedByMeSet.Contains(u.Id),
                isMutual = likedByMeSet.Contains(u.Id),
                LikedAt = u.CreatedAt
            })
            .ToList();

        return Ok(new { items, nextCursor });
    }

    // ──────────────────────────────────────────────────────────────
    // Список пользователей, которые лайкнули текущего
    // ──────────────────────────────────────────────────────────────
    [HttpGet("likes-me")]
    public async Task<IActionResult> GetLikesMe(
        [FromQuery] int count = 20,
        [FromQuery] string? cursor = null)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser == null) return Unauthorized();

        count = Math.Clamp(count, 1, 100);
        var blockedIds = GetBlockedUserIdsQuery(currentUser.Id);

        CursorDto? cur = null;
        if (!string.IsNullOrWhiteSpace(cursor))
        {
            try { cur = DecodeCursor(cursor); }
            catch { return BadRequest("Неверный курсор"); }
        }

        var query = _context.Likes
            .AsNoTracking()
            .Where(l => l.ToUserId == currentUser.Id && !l.IsDislike)
            .Where(l => !_context.Likes.Any(reverse =>
                reverse.FromUserId == currentUser.Id &&
                reverse.ToUserId == l.FromUserId &&
                !reverse.IsDislike))
            .Where(l => !blockedIds.Contains(l.FromUserId));

        if (cur != null)
        {
            var curCreatedAt = cur.CreatedAt;
            var curId = cur.Id;
            query = query.Where(l =>
                l.CreatedAt < curCreatedAt ||
                (l.CreatedAt == curCreatedAt && l.Id < curId));
        }

        var rawUsers = await query
            .OrderByDescending(l => l.CreatedAt)
            .ThenByDescending(l => l.Id)
            .Take(count + 1)
            .Select(l => new
            {
                LikeId = l.Id,
                l.CreatedAt,
                l.FromUser.Id,
                l.FromUser.Nickname,
                l.FromUser.FirstName,
                l.FromUser.LastName,
                l.FromUser.Bio,
                l.FromUser.City,
                l.FromUser.JobTitle,
                l.FromUser.BirthDate,
                AvatarUrl = l.FromUser.AvatarUrl ?? "/avatars/default-avatar.jpg"
            })
            .ToListAsync();

        var hasMore = rawUsers.Count > count;
        if (hasMore)
            rawUsers = rawUsers.Take(count).ToList();

        var targetIds = rawUsers.Select(u => u.Id).ToList();
        var likedByMeIds = targetIds.Count == 0
            ? new List<string>()
            : await _context.Likes
                .AsNoTracking()
                .Where(l => l.FromUserId == currentUser.Id && !l.IsDislike && targetIds.Contains(l.ToUserId))
                .Select(l => l.ToUserId)
                .ToListAsync();

        var likedByMeSet = new HashSet<string>(likedByMeIds, StringComparer.Ordinal);

        string? nextCursor = null;
        if (hasMore && rawUsers.Count > 0)
        {
            var last = rawUsers.Last();
            nextCursor = EncodeCursor(new CursorDto
            {
                CreatedAt = last.CreatedAt,
                Id = last.LikeId
            });
        }

        var items = rawUsers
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
                isLikedByMe = likedByMeSet.Contains(u.Id),
                likedByMe = likedByMeSet.Contains(u.Id),
                isMutual = false,
                LikedAt = u.CreatedAt
            })
            .ToList();

        return Ok(new { items, nextCursor });
    }

    [HttpGet("disliked-by-me")]
    public async Task<IActionResult> GetDislikedByMe(
        [FromQuery] int count = 20,
        [FromQuery] string? cursor = null)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser == null) return Unauthorized();

        count = Math.Clamp(count, 1, 100);
        var blockedIds = GetBlockedUserIdsQuery(currentUser.Id);

        CursorDto? cur = null;
        if (!string.IsNullOrWhiteSpace(cursor))
        {
            try { cur = DecodeCursor(cursor); }
            catch { return BadRequest("Неверный курсор"); }
        }

        var query = _context.Likes
            .AsNoTracking()
            .Where(l => l.FromUserId == currentUser.Id && l.IsDislike)
            .Where(l => !blockedIds.Contains(l.ToUserId));

        if (cur != null)
        {
            var curCreatedAt = cur.CreatedAt;
            var curId = cur.Id;
            query = query.Where(l =>
                l.CreatedAt < curCreatedAt ||
                (l.CreatedAt == curCreatedAt && l.Id < curId));
        }

        var rawUsers = await query
            .OrderByDescending(l => l.CreatedAt)
            .ThenByDescending(l => l.Id)
            .Take(count + 1)
            .Select(l => new
            {
                LikeId = l.Id,
                l.CreatedAt,
                l.ToUser.Id,
                l.ToUser.Nickname,
                l.ToUser.FirstName,
                l.ToUser.LastName,
                l.ToUser.Bio,
                l.ToUser.City,
                l.ToUser.JobTitle,
                l.ToUser.BirthDate,
                AvatarUrl = l.ToUser.AvatarUrl ?? "/avatars/default-avatar.jpg"
            })
            .ToListAsync();

        var hasMore = rawUsers.Count > count;
        if (hasMore)
            rawUsers = rawUsers.Take(count).ToList();

        string? nextCursor = null;
        if (hasMore && rawUsers.Count > 0)
        {
            var last = rawUsers.Last();
            nextCursor = EncodeCursor(new CursorDto
            {
                CreatedAt = last.CreatedAt,
                Id = last.LikeId
            });
        }

        var items = rawUsers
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
                DislikedAt = u.CreatedAt
            })
            .ToList();

        return Ok(new { items, nextCursor });
    }

    [HttpGet("blacklist")]
    public async Task<IActionResult> GetBlacklist(
        [FromQuery] int count = 20,
        [FromQuery] string? cursor = null)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser == null) return Unauthorized();

        count = Math.Clamp(count, 1, 100);

        CursorDto? cur = null;
        if (!string.IsNullOrWhiteSpace(cursor))
        {
            try { cur = DecodeCursor(cursor); }
            catch { return BadRequest("Неверный курсор"); }
        }

        var query = _context.UserBlocks
            .AsNoTracking()
            .Where(b => b.BlockerId == currentUser.Id);

        if (cur != null)
        {
            var curCreatedAt = cur.CreatedAt;
            var curId = cur.Id;
            query = query.Where(b =>
                b.CreatedAt < curCreatedAt ||
                (b.CreatedAt == curCreatedAt && b.Id < curId));
        }

        var rawUsers = await query
            .OrderByDescending(b => b.CreatedAt)
            .ThenByDescending(b => b.Id)
            .Take(count + 1)
            .Join(
                _context.Users.AsNoTracking(),
                b => b.BlockedId,
                u => u.Id,
                (b, u) => new
                {
                    BlockId = b.Id,
                    b.CreatedAt,
                    u.Id,
                    u.Nickname,
                    u.FirstName,
                    u.LastName,
                    u.Bio,
                    u.City,
                    u.JobTitle,
                    u.BirthDate,
                    AvatarUrl = u.AvatarUrl ?? "/avatars/default-avatar.jpg"
                })
            .ToListAsync();

        var hasMore = rawUsers.Count > count;
        if (hasMore)
            rawUsers = rawUsers.Take(count).ToList();

        string? nextCursor = null;
        if (hasMore && rawUsers.Count > 0)
        {
            var last = rawUsers.Last();
            nextCursor = EncodeCursor(new CursorDto
            {
                CreatedAt = last.CreatedAt,
                Id = last.BlockId
            });
        }

        var items = rawUsers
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
                BlockedAt = u.CreatedAt
            })
            .ToList();

        return Ok(new { items, nextCursor });
    }

    [HttpGet("internal/blocks/exists")]
    [AllowAnonymous]
    public async Task<ActionResult<BlockCheckResponse>> IsBlockedInternal(
        [FromQuery] string userId,
        [FromQuery] string otherUserId)
    {
        if (!IsInternalRequestAuthorized())
        {
            return Unauthorized();
        }

        if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(otherUserId))
        {
            return BadRequest("userId and otherUserId are required.");
        }

        var blocked = await _context.UserBlocks
            .AsNoTracking()
            .AnyAsync(b =>
                (b.BlockerId == userId && b.BlockedId == otherUserId) ||
                (b.BlockerId == otherUserId && b.BlockedId == userId));

        return Ok(new BlockCheckResponse(blocked));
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
        [FromQuery] string? q = null,       // поиск по FirstName/LastName или Nickname если начинается с "@"
        [FromQuery] string? cursor = null
    )
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser == null) return Unauthorized();

        count = Math.Clamp(count, 1, 100);
        var blockedIds = GetBlockedUserIdsQuery(currentUser.Id);

        CursorDto? cur = null;
        if (!string.IsNullOrWhiteSpace(cursor))
        {
            try { cur = DecodeCursor(cursor); }
            catch { return BadRequest("Неверный курсор"); }
        }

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
                FriendshipId = f.Id,
                FriendId = (f.UserId1 == currentUser.Id) ? f.UserId2 : f.UserId1,
                f.BecameFriendsAt
            })
            .Where(f => !blockedIds.Contains(f.FriendId));

        // 2) Джойним на пользователей
        var queryable = friendsBase
            .Join(
                _context.Users.AsNoTracking(),
                f => f.FriendId,
                u => u.Id,
                (f, u) => new
                {
                    f.FriendshipId,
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

        var queryableForItems = queryable;
        if (cur != null)
        {
            var curCreatedAt = cur.CreatedAt;
            var curId = cur.Id;
            queryableForItems = queryableForItems.Where(x =>
                x.BecameFriendsAt < curCreatedAt ||
                (x.BecameFriendsAt == curCreatedAt && x.FriendshipId < curId));
        }

        // 5) Берём нужное количество карточек (если друзей меньше count - вернутся все)
        var rawItems = await queryableForItems
            .OrderByDescending(x => x.BecameFriendsAt)
            .ThenByDescending(x => x.FriendshipId)
            .Take(count + 1)
            .Select(x => new
            {
                x.FriendshipId,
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

        var hasMore = rawItems.Count > count;
        if (hasMore)
            rawItems = rawItems.Take(count).ToList();

        string? nextCursor = null;
        if (hasMore && rawItems.Count > 0)
        {
            var last = rawItems.Last();
            nextCursor = EncodeCursor(new CursorDto
            {
                CreatedAt = last.BecameFriendsAt,
                Id = last.FriendshipId
            });
        }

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
            nextCursor,
            total
        });
    }

    private sealed class CursorDto
    {
        public DateTime CreatedAt { get; set; }
        public int Id { get; set; }
    }

    private static string EncodeCursor(CursorDto dto)
    {
        var json = JsonSerializer.Serialize(dto);
        var bytes = Encoding.UTF8.GetBytes(json);

        return Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    private static CursorDto DecodeCursor(string cursor)
    {
        var padded = cursor
            .Replace('-', '+')
            .Replace('_', '/');

        switch (padded.Length % 4)
        {
            case 2: padded += "=="; break;
            case 3: padded += "="; break;
        }

        var json = Encoding.UTF8.GetString(Convert.FromBase64String(padded));

        return JsonSerializer.Deserialize<CursorDto>(json)
            ?? throw new InvalidOperationException("Invalid cursor payload");
    }

    private IQueryable<string> GetBlockedUserIdsQuery(string userId)
        => _context.UserBlocks
            .AsNoTracking()
            .Where(b => b.BlockerId == userId || b.BlockedId == userId)
            .Select(b => b.BlockerId == userId ? b.BlockedId : b.BlockerId);

    private Task<bool> IsBlockedAsync(string userId, string otherUserId)
        => _context.UserBlocks
            .AsNoTracking()
            .AnyAsync(b =>
                (b.BlockerId == userId && b.BlockedId == otherUserId) ||
                (b.BlockerId == otherUserId && b.BlockedId == userId));

    private static string BuildPairKey(string userId1, string userId2)
        => string.CompareOrdinal(userId1, userId2) < 0
            ? $"{userId1}_{userId2}"
            : $"{userId2}_{userId1}";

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

    private async Task SendNotificationAsync(
        string userId,
        string type,
        object payload,
        string? idempotencyKey = null)
    {
        var apiKey = _configuration["NotificationService:InternalApiKey"];
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            _logger.LogWarning("NotificationService:InternalApiKey not configured, skipping notifications.");
            return;
        }

        var payloadJson = JsonSerializer.Serialize(payload);
        var request = new InternalNotificationRequest(userId, type, payloadJson, idempotencyKey);
        var client = _httpClientFactory.CreateClient("NotificationService");

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, "/api/notifications/internal")
        {
            Content = JsonContent.Create(request)
        };

        httpRequest.Headers.Add("X-Internal-Api-Key", apiKey);
        if (!string.IsNullOrWhiteSpace(idempotencyKey))
            httpRequest.Headers.Add("Idempotency-Key", idempotencyKey);

        try
        {
            var response = await client.SendAsync(httpRequest);
            if (!response.IsSuccessStatusCode)
            {
                    _logger.LogWarning("NotificationService responded with {StatusCode}.",
                        response.StatusCode);
            }
        }
        catch (Exception ex)
        {
                _logger.LogWarning(ex, "Failed to send notification to NotificationService.");
        }
    }

    private async Task CreateConversationAsync(
        string userId1,
        string userId2,
        string? idempotencyKey = null)
    {
        var apiKey = _configuration["MessengerService:InternalApiKey"];
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            _logger.LogWarning("MessengerService:InternalApiKey not configured, skipping conversation creation.");
            return;
        }

        var client = _httpClientFactory.CreateClient("MessengerService");

        using var httpRequest = new HttpRequestMessage(HttpMethod.Post, "/api/internal/conversations/create")
        {
            Content = JsonContent.Create(new { userId1, userId2 })
        };

        httpRequest.Headers.Add("X-Internal-Api-Key", apiKey);
        if (!string.IsNullOrWhiteSpace(idempotencyKey))
            httpRequest.Headers.Add("Idempotency-Key", idempotencyKey);

        try
        {
            var response = await client.SendAsync(httpRequest);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("MessengerService responded with {StatusCode} while creating conversation.",
                    response.StatusCode);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to create conversation in MessengerService.");
        }
    }

    private bool IsInternalRequestAuthorized()
    {
        var apiKey = _configuration["InternalAuth:ApiKey"];
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            return false;
        }

        if (!Request.Headers.TryGetValue(InternalApiKeyHeader, out var providedKey))
        {
            return false;
        }

        return string.Equals(providedKey.ToString(), apiKey, StringComparison.Ordinal);
    }

    private record InternalNotificationRequest(
        string UserId,
        string Type,
        string? PayloadJson,
        string? IdempotencyKey);
    public record BlockCheckResponse(bool Blocked);
    public sealed record SetReactionRequest(string State);
}
