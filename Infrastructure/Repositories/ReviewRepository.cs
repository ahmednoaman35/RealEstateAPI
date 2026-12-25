using Microsoft.EntityFrameworkCore;
using RealEstateAPI.Domain.Entities;
using RealEstateAPI.Infrastructure.Data;
using RealEstateAPI.Infrastructure.Repositories.Interfaces;

namespace RealEstateAPI.Infrastructure.Repositories;

public class ReviewRepository : BaseRepository<Review>, IReviewRepository
{
    public ReviewRepository(ApplicationDbContext context) : base(context)
    {
    }

    public async Task<(List<Review> Items, int Total)> GetPageByPropertyAsync(
        Guid propertyId, int pageNumber, int pageSize)
    {
        pageNumber = Math.Max(1, pageNumber);
        pageSize = Math.Clamp(pageSize, 1, 100);

        // The query filters would hide a review whose author was deleted later
        var query = _dbSet
            .IgnoreQueryFilters()
            .Where(r => r.PropertyId == propertyId && !r.IsDeleted);

        var total = await query.CountAsync();
        var items = await query
            .OrderByDescending(r => r.CreatedAt)
            .ThenBy(r => r.Id)
            .Skip((pageNumber - 1) * pageSize)
            .Take(pageSize)
            .Include(r => r.Property)
            .Include(r => r.User)
            .AsNoTracking()
            .ToListAsync();

        return (items, total);
    }
}
