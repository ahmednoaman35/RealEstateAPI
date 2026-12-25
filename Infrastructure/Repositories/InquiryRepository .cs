using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using RealEstateAPI.Domain.Entities;
using RealEstateAPI.Infrastructure.Data;
using RealEstateAPI.Infrastructure.Repositories.Interfaces;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace RealEstateAPI.Infrastructure.Repositories
{
    public class InquiryRepository : BaseRepository<Inquiry>, IInquiryRepository
    {
        public InquiryRepository(ApplicationDbContext context) : base(context)
        {
        }

        public async Task<Inquiry?> GetByIdWithDetailsAsync(Guid id)
        {
            return await WithDetails()
                .FirstOrDefaultAsync(i => i.Id == id);
        }

        public async Task<(List<Inquiry> Items, int Total)> GetPageWithDetailsAsync(
            Expression<Func<Inquiry, bool>>? filter, int pageNumber, int pageSize)
        {
            pageNumber = Math.Max(1, pageNumber);
            pageSize = Math.Clamp(pageSize, 1, 100);

            var query = WithDetails();
            if (filter != null)
                query = query.Where(filter);

            var total = await query.CountAsync();
            var items = await query
                .OrderByDescending(i => i.CreatedAt)
                .ThenBy(i => i.Id)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (items, total);
        }

        // The query filters would drop an inquiry whose property was deleted later, so only the
        // inquiry's own flag is checked here
        private IQueryable<Inquiry> WithDetails()
        {
            return _dbSet
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Where(i => !i.IsDeleted)
                .Include(i => i.Property)
                .ThenInclude(p => p.Owner)
                .Include(i => i.User);
        }



    }
}
