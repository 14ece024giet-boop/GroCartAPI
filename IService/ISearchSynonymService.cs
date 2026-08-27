using GroCartAPI.Models;

namespace GroCartAPI.IService
{
    public interface ISearchSynonymService
    {
        Task<List<string>> ExpandSearchTermsAsync(string rawSearchTerm);
        Task<List<SearchSynonym>> GetAllSynonymsAsync();
        Task<SearchSynonym> AddSynonymAsync(string keyword, string synonyms);
        Task<SearchSynonym?> UpdateSynonymAsync(int id, string keyword, string synonyms, bool isActive);
        Task<bool> DeleteSynonymAsync(int id);
    }
}
