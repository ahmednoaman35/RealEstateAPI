using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RealEstateAPI.Application.DTOs.Common;
using RealEstateAPI.Application.DTOs.WhatsApp;
using RealEstateAPI.Infrastructure.Data;
using RealEstateAPI.Services;
using System;
using System.Security.Claims;

namespace RealEstateAPI.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class WhatsappController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly IWhatsAppService _whatsAppService;

            public WhatsappController(ApplicationDbContext context, IWhatsAppService whatsAppService)
            {
                _context = context;
                _whatsAppService = whatsAppService;
            }

        [HttpGet("property/{propertyId}")]
        public async Task<IActionResult> GetPropertyWhatsAppLink(Guid propertyId)
        {
            // جيب العقار مع صاحبه
            var property = await _context.Properties
                .Include(p => p.Owner)  // ✅ Owner مش User
                .FirstOrDefaultAsync(p => p.Id == propertyId);

            if (property?.Owner == null)
                return NotFound(new { message = "العقار مش موجود" });

            var owner = property.Owner;  // ✅ Owner مش User

            if (!owner.EnableWhatsApp)
                return BadRequest(new { message = "الوسيط مش بيقبل تواصل عبر واتساب" });

            var number = _whatsAppService.GetContactNumber(owner);

            if (number == null)
                return BadRequest(new { message = "مفيش رقم متاح للتواصل" });

            var message = $"مرحباً {owner.FirstName}،\n" +
                         $"أنا مهتم بالعقار: {property.Title}\n" +
                         $"هل هو لا يزال متاحاً؟";

            var link = _whatsAppService.GenerateLink(number, message);

            return Ok(new
            {
                link,
                ownerName = $"{owner.FirstName} {owner.LastName}",
                whatsapp = number
            });
        }

            [HttpGet("user/{userId}")]  
        public async Task<IActionResult> GetUserWhatsAppLink(Guid userId, [FromQuery] string? message = null)
            {
                var user = await _context.Users.FindAsync(userId);

                if (user == null)
                    return NotFound(new { message = "المستخدم مش موجود" });

                if (!user.EnableWhatsApp)
                    return BadRequest(new { message = "المستخدم مش بيقبل تواصل عبر واتساب" });

                var number = _whatsAppService.GetContactNumber(user);

                if (number == null)
                    return BadRequest(new { message = "مفيش رقم متاح للتواصل" });

                var defaultMessage = message ?? $"مرحباً {user.FirstName}، أريد الاستفسار عن عقاراتك";
                var link = _whatsAppService.GenerateLink(number, defaultMessage);

                return Ok(new { link });
            }

        /// <summary>
        /// إعدادات واتساب للمستخدم الحالي
        /// </summary>
        [HttpGet("settings")]
        [Authorize]
        public async Task<IActionResult> GetSettings()
        {
            var user = await GetCurrentUserAsync();
            if (user == null)
                return NotFound(ApiResponse<object>.FailureResponse("المستخدم مش موجود"));

            return Ok(ApiResponse<WhatsAppSettingsDto>.SuccessResponse(ToSettings(user), "OK"));
        }

        /// <summary>
        /// تعديل رقم واتساب وتشغيله أو إيقافه للمستخدم الحالي
        /// </summary>
        [HttpPut("settings")]
        [Authorize]
        public async Task<IActionResult> UpdateSettings([FromBody] UpdateWhatsAppSettingsDto dto)
        {
            var user = await GetCurrentUserAsync();
            if (user == null)
                return NotFound(ApiResponse<object>.FailureResponse("المستخدم مش موجود"));

            string? number = null;
            if (!string.IsNullOrWhiteSpace(dto.WhatsAppNumber))
            {
                number = _whatsAppService.NormalizeNumber(dto.WhatsAppNumber);
                if (number == null)
                    return BadRequest(ApiResponse<object>.FailureResponse(
                        "رقم واتساب غير صالح. اكتبه مثل 01012345678 أو برمز الدولة"));
            }

            user.WhatsAppNumber = number == null ? null : "+" + number;
            user.EnableWhatsApp = dto.EnableWhatsApp;
            user.UpdatedAt = DateTime.UtcNow;
            await _context.SaveChangesAsync();

            return Ok(ApiResponse<WhatsAppSettingsDto>.SuccessResponse(ToSettings(user), "تم الحفظ"));
        }

        private async Task<User?> GetCurrentUserAsync()
        {
            return Guid.TryParse(base.User.FindFirstValue(ClaimTypes.NameIdentifier), out var id)
                ? await _context.Users.FirstOrDefaultAsync(u => u.Id == id)
                : null;
        }

        private WhatsAppSettingsDto ToSettings(User user)
        {
            var active = _whatsAppService.GetContactNumber(user);
            return new WhatsAppSettingsDto
            {
                WhatsAppNumber = user.WhatsAppNumber,
                EnableWhatsApp = user.EnableWhatsApp,
                ActiveNumber = active == null ? null : "+" + active
            };
        }
        }
    }

