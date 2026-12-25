using System.Linq.Expressions;
using RealEstateAPI.Application.DTOs.Property;
using RealEstateAPI.Domain.Entities;
using RealEstateAPI.Domain.Interfaces;

namespace RealEstateAPI.Infrastructure.Repositories.Interfaces;

public interface IUserRepository : IBaseRepository<User>
{
    Task<User?> GetByEmailAsync(string email);
}

public interface IPropertyRepository : IBaseRepository<Property>
{
    Task<Property?> GetByIdWithDetailsAsync(Guid id);
    Task<Property?> GetByIdWithImagesAsync(Guid id);
    Task<(List<Property> Properties, int TotalCount)> GetFilteredPropertiesAsync(PropertyFilterDto filter);
    Task<List<Property>> GetByOwnerIdAsync(Guid ownerId);
}

public interface IFavoriteRepository : IBaseRepository<Favorite>
{
    /// <summary>
    /// One page of the user's favorite properties, most recently added first, with owner and images
    /// </summary>
    Task<(List<Property> Items, int Total)> GetPropertiesPageAsync(Guid userId, int pageNumber, int pageSize);
    Task<List<Guid>> GetPropertyIdsAsync(Guid userId);

    /// <summary>
    /// Brings back a favorite the user removed earlier; false if there is none
    /// </summary>
    Task<bool> RestoreAsync(Guid propertyId, Guid userId);
}

public interface IReviewRepository : IBaseRepository<Review>
{
    /// <summary>
    /// One page of a property's reviews, newest first, with the property and the author loaded
    /// </summary>
    Task<(List<Review> Items, int Total)> GetPageByPropertyAsync(Guid propertyId, int pageNumber, int pageSize);
}

    public interface IInquiryRepository : IBaseRepository<Inquiry>
{
    Task<Inquiry?> GetByIdWithDetailsAsync(Guid id);

    /// <summary>
    /// One page of inquiries, newest first, with the property and the sender loaded
    /// </summary>
    Task<(List<Inquiry> Items, int Total)> GetPageWithDetailsAsync(
        Expression<Func<Inquiry, bool>>? filter, int pageNumber, int pageSize);
}
