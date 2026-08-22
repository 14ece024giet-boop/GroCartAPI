using GroCartAPI.Models;
using System.Threading.Tasks;

namespace GroCartAPI.IService
{
    public interface IErrorLogService
    {
        Task LogErrorAsync(ApiErrorLog errorLog);
    }
}
