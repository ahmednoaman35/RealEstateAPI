using AutoMapper;
using Microsoft.Extensions.Logging;
using RealEstateAPI.Application.DTOs.Common;
using RealEstateAPI.Application.DTOs.Inquiry;
using RealEstateAPI.Application.Interfaces;
using RealEstateAPI.Domain.Entities;
using RealEstateAPI.Domain.Interfaces;
using RealEstateAPI.Infrastructure.Repositories;
using RealEstateAPI.Infrastructure.Repositories.Interfaces;
using RealEstateAPI.Services;

namespace RealEstateAPI.Application.Services;

/// <summary>
/// Inquiry service for managing property inquiries
/// </summary>
public class InquiryService : IInquiryService
{
    private readonly IInquiryRepository _inquiryRepository;
    private readonly IMapper _mapper;
    private readonly IWhatsAppService _whatsAppService;
    private readonly ILogger<InquiryService> _logger;

    public InquiryService(
        IInquiryRepository inquiryRepository,
        IMapper mapper,
        IWhatsAppService whatsAppService,
        ILogger<InquiryService> logger)
    {
        _inquiryRepository = inquiryRepository;
        _mapper = mapper;
        _whatsAppService = whatsAppService;
        _logger = logger;
    }

    public async Task<InquiryDto?> GetByIdAsync(Guid id, Guid userId, bool isAdmin)
    {
        try
        {
            var inquiry = await _inquiryRepository.GetByIdWithDetailsAsync(id);
            if (inquiry == null)
            {
                return null;
            }

            var isReceiver = isAdmin || inquiry.Property.OwnerId == userId;
            if (!isReceiver && inquiry.UserId != userId)
            {
                _logger.LogWarning("Unauthorized read attempt for inquiry: {InquiryId} by user: {UserId}",
                    id, userId);
                return null;
            }

            return isReceiver ? ToReceivedDto(inquiry) : _mapper.Map<InquiryDto>(inquiry);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving inquiry: {InquiryId}", id);
            throw;
        }
    }

    public async Task<PagedResponse<InquiryDto>> GetUserInquiriesAsync(Guid userId, int pageNumber, int pageSize)
    {
        try
        {
            var (items, total) = await _inquiryRepository.GetPageWithDetailsAsync(
                i => i.UserId == userId, pageNumber, pageSize);

            return new PagedResponse<InquiryDto>(
                _mapper.Map<List<InquiryDto>>(items), pageNumber, pageSize, total);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving inquiries for user: {UserId}", userId);
            throw;
        }
    }

    public async Task<PagedResponse<InquiryDto>> GetReceivedInquiriesAsync(Guid ownerId, int pageNumber, int pageSize)
    {
        try
        {
            var (items, total) = await _inquiryRepository.GetPageWithDetailsAsync(
                i => i.Property.OwnerId == ownerId, pageNumber, pageSize);

            return new PagedResponse<InquiryDto>(
                items.Select(ToReceivedDto).ToList(), pageNumber, pageSize, total);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving inquiries received by user: {UserId}", ownerId);
            throw;
        }
    }

    public async Task<PagedResponse<InquiryDto>> GetAllInquiriesAsync(int pageNumber, int pageSize)
    {
        try
        {
            var (items, total) = await _inquiryRepository.GetPageWithDetailsAsync(null, pageNumber, pageSize);

            return new PagedResponse<InquiryDto>(
                items.Select(ToReceivedDto).ToList(), pageNumber, pageSize, total);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving all inquiries");
            throw;
        }
    }

    private InquiryDto ToReceivedDto(Inquiry inquiry)
    {
        var dto = _mapper.Map<InquiryDto>(inquiry);
        dto.ReplyWhatsAppUrl = _whatsAppService.GenerateLink(
            inquiry.ContactPhone,
            $"مرحباً {inquiry.User.FirstName}، بخصوص استفسارك عن العقار: {inquiry.Property.Title}");
        return dto;
    }

    public async Task<InquiryDto> CreateAsync(CreateInquiryDto dto, Guid userId)
    {
        try
        {
            var inquiry = _mapper.Map<Inquiry>(dto);
            inquiry.UserId = userId;

            var createdInquiry = await _inquiryRepository.AddAsync(inquiry);

            _logger.LogInformation(
                "Inquiry created for property: {PropertyId} by user: {UserId}",
                dto.PropertyId,
                userId);

            // Reload with the property, its owner and the sender
            var details = await _inquiryRepository.GetByIdWithDetailsAsync(createdInquiry.Id)
                ?? throw new InvalidOperationException($"Inquiry {createdInquiry.Id} was not found after saving");

            var inquiryDto = _mapper.Map<InquiryDto>(details);
            inquiryDto.WhatsAppUrl = _whatsAppService.GenerateLink(
                _whatsAppService.GetContactNumber(details.Property.Owner),
                $"مرحباً، أرسلت لك طلب تواصل بخصوص العقار: {details.Property.Title}") ?? string.Empty;

            return inquiryDto;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating inquiry");
            throw;
        }
    }

    public async Task<bool> UpdateStatusAsync(Guid id, UpdateInquiryStatusDto dto)
    {
        try
        {
            var inquiry = await _inquiryRepository.GetByIdAsync(id);
            
            if (inquiry == null || inquiry.IsDeleted)
            {
                return false;
            }

            inquiry.Status = dto.Status;
            if (!string.IsNullOrEmpty(dto.AdminResponse))
            {
                inquiry.AdminResponse = dto.AdminResponse;
                inquiry.RespondedAt = DateTime.UtcNow;
            }
            inquiry.UpdatedAt = DateTime.UtcNow;

            await _inquiryRepository.UpdateAsync(inquiry);

            _logger.LogInformation("Inquiry status updated: {InquiryId}", id);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating inquiry status: {InquiryId}", id);
            throw;
        }
    }

    public async Task<bool> DeleteAsync(Guid id, Guid userId)
    {
        try
        {
            var inquiry = await _inquiryRepository.GetByIdAsync(id);
            
            if (inquiry == null || inquiry.IsDeleted)
            {
                return false;
            }

            // Check ownership
            if (inquiry.UserId != userId)
            {
                _logger.LogWarning("Unauthorized delete attempt for inquiry: {InquiryId} by user: {UserId}", 
                    id, userId);
                return false;
            }

            inquiry.IsDeleted = true;
            inquiry.UpdatedAt = DateTime.UtcNow;
            
            await _inquiryRepository.UpdateAsync(inquiry);

            _logger.LogInformation("Inquiry deleted: {InquiryId}", id);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting inquiry: {InquiryId}", id);
            throw;
        }
    }
}
