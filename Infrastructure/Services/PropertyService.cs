using AutoMapper;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using RealEstateAPI.Application.DTOs.Common;
using RealEstateAPI.Application.DTOs.Property;
using RealEstateAPI.Application.Interfaces;
using RealEstateAPI.Domain.Entities;
using RealEstateAPI.Domain.Enums;
using RealEstateAPI.Infrastructure.Repositories.Interfaces;
using System;
using System.Linq;

namespace RealEstateAPI.Application.Services;

/// <summary>
/// Property service handling CRUD operations and filtering
/// </summary>
public class PropertyService : IPropertyService
{
    private readonly IWebHostEnvironment _webHostEnvironment;
    private readonly IPropertyRepository _propertyRepository;
    private readonly IMapper _mapper;
    private readonly ILogger<PropertyService> _logger;

    public PropertyService(
        IPropertyRepository propertyRepository,
        IMapper mapper,
        ILogger<PropertyService> logger,
        IWebHostEnvironment webHostEnvironment)
    {
        _propertyRepository = propertyRepository;
        _mapper = mapper;
        _logger = logger;
        _webHostEnvironment = webHostEnvironment;
        _mapper = mapper;
        _logger = logger;
    }



    public async Task<List<PropertyDto>> GetMyPropertiesAsync(Guid ownerId)
    {
        var properties = await _propertyRepository.GetByOwnerIdAsync(ownerId);

        return _mapper.Map<List<PropertyDto>>(properties);
    }
    public async Task<PropertyDto?> GetByIdAsync(Guid id)
    {
        try
        {
            var property = await _propertyRepository.GetByIdWithDetailsAsync(id);
            if (property == null || property.IsDeleted)
            {
                return null;
            }

            return _mapper.Map<PropertyDto>(property);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving property with ID: {PropertyId}", id);
            throw;
        }
    }



    public async Task<PagedResponse<PropertyDto>> GetAllAsync(PropertyFilterDto filter)
    {
        try
        {
            var (properties, totalCount) = await _propertyRepository.GetFilteredPropertiesAsync(filter);
            
            var propertyDtos = _mapper.Map<List<PropertyDto>>(properties);
            
            return new PagedResponse<PropertyDto>(
                propertyDtos,
                filter.PageNumber,
                filter.PageSize,
                totalCount);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error retrieving filtered properties");
            throw;
        }
    }


    public async Task<PropertyDto> CreateAsync(CreatePropertyDto dto, Guid ownerId)
    {
        var property = _mapper.Map<Property>(dto);
        property.OwnerId = ownerId;

        property.Images = new List<PropertyImage>();

        var imageUrls = await SaveImageFilesAsync(dto.Images);
        for (var i = 0; i < imageUrls.Count; i++)
        {
            property.Images.Add(new PropertyImage
            {
                ImageUrl = imageUrls[i],
                DisplayOrder = i,
                IsPrimary = i == 0
            });
        }

        var createdProperty = await _propertyRepository.AddAsync(property);

        var result = await _propertyRepository.GetByIdWithDetailsAsync(createdProperty.Id);

        return _mapper.Map<PropertyDto>(result);
    }

    public async Task<bool> UpdateAsync(Guid id, UpdatePropertyDto dto, Guid userId)
    {
        try
        {
            var property = await _propertyRepository.GetByIdAsync(id);
            
            if (property == null || property.IsDeleted)
            {
                _logger.LogWarning("Property not found: {PropertyId}", id);
                return false;
            }

            // Check ownership
            if (property.OwnerId != userId)
            {
                _logger.LogWarning("Unauthorized update attempt for property: {PropertyId} by user: {UserId}", id, userId);
                return false;
            }

            // Apply updates
            if (dto.Title != null) property.Title = dto.Title;
            if (dto.Description != null) property.Description = dto.Description;
            if (dto.Price.HasValue) property.Price = dto.Price.Value;
            if (dto.Location != null) property.Location = dto.Location;
            if (dto.City != null) property.City = dto.City;
            if (dto.State != null) property.State = dto.State;
            if (dto.ZipCode != null) property.ZipCode = dto.ZipCode;
            if (dto.Address != null) property.Address = dto.Address;
            if (dto.PropertyType.HasValue) property.PropertyType = dto.PropertyType.Value;
            if (dto.YearBuilt.HasValue) property.YearBuilt = dto.YearBuilt.Value;
            if (dto.Status.HasValue) property.Status = dto.Status.Value;
            if (dto.Bedrooms.HasValue) property.Bedrooms = dto.Bedrooms.Value;
            if (dto.Bathrooms.HasValue) property.Bathrooms = dto.Bathrooms.Value;
            if (dto.SquareFeet.HasValue) property.SquareFeet = dto.SquareFeet.Value;
            if (dto.HasParking.HasValue) property.HasParking = dto.HasParking.Value;
            if (dto.HasGarden.HasValue) property.HasGarden = dto.HasGarden.Value;
            if (dto.HasPool.HasValue) property.HasPool = dto.HasPool.Value;

            property.UpdatedAt = DateTime.UtcNow;

            await _propertyRepository.UpdateAsync(property);
            
            _logger.LogInformation("Property updated successfully: {PropertyId}", id);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating property: {PropertyId}", id);
            throw;
        }
    }

    /// <summary>
    /// Replace a property's images: keep the listed ones, soft delete the rest, append the new files.
    /// </summary>
    public async Task<bool> UpdateImagesAsync(Guid id, UpdatePropertyImagesDto dto, Guid userId)
    {
        var property = await _propertyRepository.GetByIdWithImagesAsync(id);

        if (property == null || property.OwnerId != userId)
        {
            _logger.LogWarning("Image update rejected for property: {PropertyId} by user: {UserId}", id, userId);
            return false;
        }

        var keep = dto.KeepImages ?? new List<string>();
        var kept = property.Images
            .Where(i => keep.Contains(i.ImageUrl))
            .OrderBy(i => keep.IndexOf(i.ImageUrl))
            .ToList();

        if (kept.Count == 0 && (dto.Images == null || dto.Images.Count == 0))
            throw new ArgumentException("At least one image is required");

        var newUrls = await SaveImageFilesAsync(dto.Images);

        foreach (var removed in property.Images.Except(kept))
            removed.IsDeleted = true;

        // The Id is left empty so that EF inserts these rows
        var images = kept.Concat(newUrls.Select(url => new PropertyImage { ImageUrl = url })).ToList();
        for (var i = 0; i < images.Count; i++)
        {
            images[i].DisplayOrder = i;
            images[i].IsPrimary = i == 0;
            if (i >= kept.Count) property.Images.Add(images[i]);
        }

        await _propertyRepository.UpdateAsync(property);

        _logger.LogInformation("Property images updated successfully: {PropertyId}", id);
        return true;
    }

    /// <summary>
    /// Validate all files, then store them and return their public paths.
    /// </summary>
    private async Task<List<string>> SaveImageFilesAsync(List<IFormFile>? files)
    {
        var urls = new List<string>();
        if (files == null || files.Count == 0) return urls;

        var allowedExtensions = new[] { ".jpg", ".jpeg", ".png", ".webp" };
        var allowedContentTypes = new[] { "image/jpeg", "image/png", "image/webp" };

        foreach (var file in files)
        {
            if (file == null || file.Length == 0)
                throw new ArgumentException("Image is required");

            if (file.Length > 10 * 1024 * 1024)
                throw new ArgumentException("Image size must not exceed 10MB");

            if (!allowedExtensions.Contains(Path.GetExtension(file.FileName).ToLowerInvariant())
                || !allowedContentTypes.Contains(file.ContentType?.ToLowerInvariant()))
                throw new ArgumentException("Only JPG, PNG and WebP images are allowed");
        }

        var uploadsFolder = Path.Combine(_webHostEnvironment.WebRootPath, "properties");
        Directory.CreateDirectory(uploadsFolder);

        foreach (var file in files)
        {
            var fileName = $"{Guid.NewGuid()}{Path.GetExtension(file.FileName).ToLowerInvariant()}";

            using var stream = new FileStream(Path.Combine(uploadsFolder, fileName), FileMode.Create);
            await file.CopyToAsync(stream);

            urls.Add($"/properties/{fileName}");
        }

        return urls;
    }

    public async Task<bool> DeleteAsync(Guid id, Guid userId)
    {
        try
        {
            var property = await _propertyRepository.GetByIdAsync(id);
            
            if (property == null || property.IsDeleted)
            {
                return false;
            }

            // Check ownership
            if (property.OwnerId != userId)
            {
                _logger.LogWarning("Unauthorized delete attempt for property: {PropertyId} by user: {UserId}", id, userId);
                return false;
            }

            // Soft delete
            property.IsDeleted = true;
            property.UpdatedAt = DateTime.UtcNow;
            
            await _propertyRepository.UpdateAsync(property);
            
            _logger.LogInformation("Property deleted successfully: {PropertyId}", id);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting property: {PropertyId}", id);
            throw;
        }
    }


    public async Task<bool> MarkAsSoldAsync(Guid propertyId, Guid userId)
    {
        try
        {
            var property = await _propertyRepository.GetByIdAsync(propertyId);

            if (property == null || property.IsDeleted)
                return false;

            // Ownership check
            if (property.OwnerId != userId)
                return false;

            // business rule: ·« Ì„ﬂ‰ »Ì⁄ ⁄ﬁ«— „ »«⁄ »«·›⁄·
            if (property.Status == PropertyStatus.Sold)
                return false;

            property.Status = PropertyStatus.Sold;
            property.UpdatedAt = DateTime.UtcNow;

            await _propertyRepository.UpdateAsync(property);

            _logger.LogInformation("Property marked as sold: {PropertyId}", propertyId);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error marking property as sold: {PropertyId}", propertyId);
            throw;
        }
    }
}
