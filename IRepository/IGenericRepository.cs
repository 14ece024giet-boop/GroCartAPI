using System.Linq.Expressions;

namespace GroCartAPI.IRepository
{
    public interface IGenericRepository<T> where T : class
    {
        Task<List<TResult>> GetAsync<TResult>(
            Expression<Func<T, bool>>? filter = null,
            Expression<Func<T, TResult>> selector = null,
            Func<IQueryable<T>, IQueryable<T>>? include = null,
            int? take = null
        );

        Task<T?> GetByIdAsync(object id);

        Task AddAsync(T entity);
        void Update(T entity);
        void Delete(T entity);
    }
}