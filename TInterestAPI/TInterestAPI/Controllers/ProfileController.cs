using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TInterestAPI.Data;
using TInterestAPI.DTOs;
using TInterestAPI.Models;

namespace TInterestAPI.Controllers
{
    [Authorize]
    [Route("api/[controller]")]    
    [ApiController]
    public class ProfileController : ControllerBase
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly AppDbContext _context;

        public ProfileController(UserManager<ApplicationUser> userManager, AppDbContext context)
        {
            _userManager = userManager;
            _context = context;
        }

        [HttpGet("me")]
        public async Task<ActionResult<ProfileDto>> GetMe()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return NotFound();

            var profile = await _context.Profiles.FirstOrDefaultAsync(p => p.UserId == user.Id);
            var questionnaire = await _context.Questionnaires.FirstOrDefaultAsync(q => q.UserId == user.Id);

            var dto = new ProfileDto
            {
                FirstName = user.FirstName ?? "",
                LastName = user.LastName ?? "",
                AvatarUrl = user.AvatarUrl,
                Phone = profile?.Phone,
                City = profile?.City,
                About = profile?.About,
                Education = questionnaire?.Education ?? "",
                Skills = questionnaire?.Skills ?? "",
                DesiredSalary = questionnaire?.DesiredSalary ?? 0,
                IsPublic = questionnaire?.IsPublic ?? false
            };

            return Ok(dto);
        }
    }
}