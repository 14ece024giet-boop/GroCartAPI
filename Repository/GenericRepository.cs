using GroCartAPI.Database;
using GroCartAPI.IRepository;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace GroCartAPI.Repository
{
    public class GenericRepository<T> : IGenericRepository<T> where T : class
    {
        private readonly ApplicationDbContext _context;
        private readonly DbSet<T> _dbSet;

        public GenericRepository(ApplicationDbContext context)
        {
            _context = context;
            _dbSet = context.Set<T>();
        }

        public async Task<List<TResult>> GetAsync<TResult>(
         Expression<Func<T, bool>>? filter,
         Expression<Func<T, TResult>> selector,
         Func<IQueryable<T>, IQueryable<T>>? include = null,
         int? take = null)
        {
            IQueryable<T> query = _dbSet;

            // Apply filter
            if (filter != null)
                query = query.Where(filter);

            // Apply includes
            if (include != null)
                query = include(query);

            // Apply take limit for fast performance
            if (take.HasValue && take.Value > 0)
                query = query.Take(take.Value);

            // Apply projection
            return await query.Select(selector).ToListAsync();
        }

        public async Task<T?> GetByIdAsync(object id)
        {
            return await _dbSet.FindAsync(id);
        }

        public async Task AddAsync(T entity)
        {
            await _dbSet.AddAsync(entity);
            await _context.SaveChangesAsync();
        }

        public void Update(T entity)
        {
            _dbSet.Update(entity);
            _context.SaveChanges();
        }

        public void Delete(T entity)
        {
            _dbSet.Remove(entity);
            _context.SaveChanges();
        }
    }
}