using Microsoft.EntityFrameworkCore;
using RealEstateAPI.Domain.Entities;
using RealEstateAPI.Infrastructure.Data;
using RealEstateAPI.Infrastructure.Repositories.Interfaces;

namespace RealEstateAPI.Infrastructure.Repositories;

public class FavoriteRepository : BaseRepository<Favorite>, IFavoriteRepository
{
    public FavoriteRepository(ApplicationDbContext context) : base(context)
    {
    }

    public async Task<(List<Property> Items, int Total)> GetPropertiesPageAsync(
        Guid userId, int pageNumber, int pageSize)
    {
        pageNumber = Math.Max(1, pageNumber);
        pageSize = Math.Clamp(pageSize, 1, 100);

        // Joining the filtered property set leaves out favorites whose property was deleted
        var query =
            from favorite in _dbSet
            join property in _context.Properties on favorite.PropertyId equals property.Id
            where favorite.UserId == userId
            orderby favorite.CreatedAt descending, favorite.Id
            select property;

        var total = await query.CountAsync();
        var items = await query
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Include(p => p.Owner)
            .Include(p => p.Images)
            .AsNoTracking()
            .ToListAsync();

        return (items, total);
    }

    public async Task<List<Guid>> GetPropertyIdsAsync(Guid userId)
    {
        return await _dbSet
            .Where(f => f.UserId == userId)
            .Select(f => f.PropertyId)
            .ToListAsync();
    }

    public async Task<bool> RestoreAsync(Guid propertyId, Guid userId)
    {
        var now = DateTime.UtcNow;
        return await _dbSet
            .IgnoreQueryFilters()
            .Where(f => f.PropertyId == propertyId && f.UserId == userId && f.IsDeleted)
            .ExecuteUpdateAsync(s => s
                .SetProperty(f => f.IsDeleted, false)
                .SetProperty(f => f.CreatedAt, now)
                .SetProperty(f => f.UpdatedAt, now)) > 0;
    }
}
