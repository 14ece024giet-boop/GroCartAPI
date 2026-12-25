using System.Collections.Concurrent;
using GroCartAPI.Database;
using GroCartAPI.IService;
using GroCartAPI.Models;
using Microsoft.EntityFrameworkCore;

namespace GroCartAPI.Service
{
    public class SearchSynonymService : ISearchSynonymService
    {
        private readonly ApplicationDbContext _dbContext;
        private static readonly ConcurrentDictionary<string, List<string>> _cache = new(StringComparer.OrdinalIgnoreCase);
        private static bool _isInitialized = false;
        private static readonly object _initLock = new();

        public SearchSynonymService(ApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        private async Task EnsureInitializedAsync()
        {
            if (_isInitialized) return;

            await EnsureTableExistsAsync();

            lock (_initLock)
            {
                if (_isInitialized) return;
            }

            var count = await _dbContext.SearchSynonyms.CountAsync();
            if (count == 0)
            {
                await SeedDefaultSynonymsAsync();
            }

            await RefreshCacheInternalAsync();

            lock (_initLock)
            {
                _isInitialized = true;
            }
        }

        private async Task EnsureTableExistsAsync()
        {
            if (_dbContext.Database.IsNpgsql()) return;
            try
            {
                var sql = @"
IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[SearchSynonyms]') AND type in (N'U'))
BEGIN
    CREATE TABLE [dbo].[SearchSynonyms] (
        [Id] INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [Keyword] NVARCHAR(100) NOT NULL,
        [Synonyms] NVARCHAR(500) NOT NULL,
        [IsActive] BIT NOT NULL DEFAULT 1,
        [CreatedAt] DATETIME2 NOT NULL DEFAULT GETUTCDATE()
    );
    CREATE INDEX [IX_SearchSynonyms_Keyword] ON [dbo].[SearchSynonyms]([Keyword]);
END";
                await _dbContext.Database.ExecuteSqlRawAsync(sql);
            }
            catch
            {
                // Ignore if table exists or permission issue
            }
        }

        private async Task SeedDefaultSynonymsAsync()
        {
            var defaults = new List<(string Keyword, string Synonyms)>
            {
                ("namak", "salt,namak,tata salt"),
                ("salt", "salt,namak"),
                ("cheeni", "sugar,cheeni,chini,shakkar"),
                ("chini", "sugar,cheeni,chini,shakkar"),
                ("shakkar", "sugar,cheeni,chini,shakkar"),
                ("sugar", "sugar,cheeni,chini,shakkar"),
                ("tel", "oil,refined,mustard,sunflower,cooking oil"),
                ("tail", "oil,refined,mustard,sunflower"),
                ("oil", "oil,refined,mustard,sunflower"),
                ("ghee", "ghee,clarified butter,amul ghee"),
                ("doodh", "milk,amul,dairy,doodh"),
                ("dudh", "milk,amul,dairy,doodh"),
                ("milk", "milk,amul,dairy,doodh"),
                ("dahi", "curd,yogurt,dahi"),
                ("curd", "curd,yogurt,dahi"),
                ("paneer", "paneer,cottage cheese"),
                ("makhan", "butter,amul butter,makhan"),
                ("makkhan", "butter,amul butter,makhan"),
                ("butter", "butter,amul butter,makhan"),
                ("chawal", "rice,basmati,sona masoori,kolam,chawal"),
                ("chaawal", "rice,basmati,sona masoori,kolam,chawal"),
                ("rice", "rice,basmati,sona masoori,kolam,chawal"),
                ("atta", "atta,flour,wheat,sharbati,chakki"),
                ("aata", "atta,flour,wheat,sharbati,chakki"),
                ("flour", "atta,flour,maida,besan"),
                ("maida", "maida,all purpose flour"),
                ("besan", "besan,gram flour"),
                ("sooji", "sooji,suji,rava,semolina"),
                ("suji", "sooji,suji,rava,semolina"),
                ("rava", "sooji,suji,rava,semolina"),
                ("poha", "poha,flattened rice"),
                ("daal", "dal,daal,toor,moong,chana,urad,masoor,pulses"),
                ("dal", "dal,daal,toor,moong,chana,urad,masoor,pulses"),
                ("toor", "toor,tur,arhar,toor dal"),
                ("tur", "toor,tur,arhar,toor dal"),
                ("arhar", "toor,tur,arhar,toor dal"),
                ("moong", "moong,mung,moong dal"),
                ("chana", "chana,chole,chana dal,kabuli"),
                ("rajma", "rajma,kidney beans"),
                ("masoor", "masoor,red lentil"),
                ("urad", "urad,urad dal"),
                ("haldi", "turmeric,haldi"),
                ("turmeric", "turmeric,haldi"),
                ("mirchi", "chilli,chili,red chilli,green chilli,mirchi"),
                ("mirch", "chilli,chili,mirchi"),
                ("chilli", "chilli,chili,mirchi"),
                ("dhaniya", "coriander,dhaniya"),
                ("coriander", "coriander,dhaniya"),
                ("jeera", "cumin,jeera,zeera"),
                ("zeera", "cumin,jeera,zeera"),
                ("cumin", "cumin,jeera,zeera"),
                ("sarso", "mustard,sarso,rai"),
                ("rai", "mustard,sarso,rai"),
                ("hing", "asafoetida,hing"),
                ("elaichi", "cardamom,elaichi"),
                ("laung", "clove,cloves,laung"),
                ("kali mirch", "black pepper,kali mirch,pepper"),
                ("masala", "masala,spice,spices,garam masala"),
                ("chai", "tea,chai,taj mahal,red label,tata tea"),
                ("tea", "tea,chai,taj mahal,red label,tata tea"),
                ("coffee", "coffee,nescafe,bru"),
                ("biscuit", "biscuit,biscuits,cookies,parle,britannia,oreo"),
                ("biskut", "biscuit,biscuits,cookies,parle,britannia,oreo"),
                ("cookies", "cookies,biscuit,biscuits"),
                ("chips", "chips,crisps,lays,kurkure,bingo"),
                ("namkeen", "namkeen,bhujia,haldiram,bikaji,sev"),
                ("bhujia", "bhujia,namkeen,haldiram,bikaji,sev"),
                ("noodles", "noodles,maggi,yippee,instant noodles"),
                ("maggi", "noodles,maggi,instant noodles"),
                ("pasta", "pasta,macaroni"),
                ("ketchup", "ketchup,sauce,kissan,maggi"),
                ("sauce", "sauce,ketchup"),
                ("bread", "bread,sandwich bread,brown bread,white bread"),
                ("sabun", "soap,bath soap,dettol,dove,lifebuoy,lux"),
                ("soap", "soap,bath soap,dettol,dove,lifebuoy,lux,sabun"),
                ("shampoo", "shampoo,head and shoulders,dove,pantene,clinic plus"),
                ("toothpaste", "toothpaste,colgate,pepsodent,dabur red,closeup"),
                ("manjan", "toothpaste,colgate,pepsodent,dabur red"),
                ("detergent", "detergent,washing powder,surf excel,aerial,tide,wheel"),
                ("surf", "detergent,washing powder,surf excel,aerial,tide"),
                ("dishwash", "dishwash,vim,prill,exo"),
                ("cleaner", "floor cleaner,lizol,harpic,cleaner,domex"),
                ("handwash", "handwash,hand wash,dettol,lifebuoy"),
                ("anda", "egg,eggs,anda"),
                ("ande", "egg,eggs,anda"),
                ("egg", "egg,eggs,anda"),
                ("aloo", "potato,potatoes,aloo"),
                ("alu", "potato,potatoes,aloo"),
                ("potato", "potato,potatoes,aloo"),
                ("pyaz", "onion,onions,pyaz,kanda"),
                ("pyaaz", "onion,onions,pyaz,kanda"),
                ("kanda", "onion,onions,pyaz,kanda"),
                ("onion", "onion,onions,pyaz"),
                ("tamatar", "tomato,tomatoes,tamatar"),
                ("tomato", "tomato,tomatoes,tamatar"),
                ("adrak", "ginger,adrak"),
                ("ginger", "ginger,adrak"),
                ("lehsun", "garlic,lehsun,lahsun"),
                ("lahsun", "garlic,lehsun,lahsun"),
                ("garlic", "garlic,lehsun"),
                ("nimbu", "lemon,nimbu"),
                ("lemon", "lemon,nimbu")
            };

            foreach (var item in defaults)
            {
                _dbContext.SearchSynonyms.Add(new SearchSynonym
                {
                    Keyword = item.Keyword.ToLower().Trim(),
                    Synonyms = item.Synonyms.ToLower().Trim(),
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                });
            }

            await _dbContext.SaveChangesAsync();
        }

        private async Task RefreshCacheInternalAsync()
        {
            try
            {
                var list = await _dbContext.SearchSynonyms
                    .Where(s => s.IsActive)
                    .ToListAsync();

                _cache.Clear();
                foreach (var item in list)
                {
                    var synonymsList = item.Synonyms
                        .Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries)
                        .Select(s => s.Trim().ToLower())
                        .Distinct()
                        .ToList();

                    if (!synonymsList.Contains(item.Keyword.ToLower().Trim()))
                    {
                        synonymsList.Add(item.Keyword.ToLower().Trim());
                    }

                    _cache[item.Keyword.ToLower().Trim()] = synonymsList;
                }
            }
            catch
            {
                // Fallback to minimal static synonyms if DB error
                _cache.TryAdd("namak", new List<string> { "salt", "namak" });
                _cache.TryAdd("cheeni", new List<string> { "sugar", "cheeni" });
                _cache.TryAdd("tel", new List<string> { "oil", "tel" });
                _cache.TryAdd("daal", new List<string> { "dal", "toor", "moong", "pulses" });
            }
        }

        public async Task<List<string>> ExpandSearchTermsAsync(string rawSearchTerm)
        {
            if (string.IsNullOrWhiteSpace(rawSearchTerm))
            {
                return new List<string>();
            }

            await EnsureInitializedAsync();

            var cleaned = rawSearchTerm.Trim().ToLower();
            var tokens = cleaned.Split(new[] { ' ', ',', '-' }, StringSplitOptions.RemoveEmptyEntries);
            var expanded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // Always add original search string and individual tokens
            expanded.Add(cleaned);
            foreach (var token in tokens)
            {
                expanded.Add(token);
            }

            // Check full phrase synonym
            if (_cache.TryGetValue(cleaned, out var phraseSynonyms))
            {
                foreach (var s in phraseSynonyms)
                {
                    expanded.Add(s);
                }
            }

            // Check each individual word token synonym
            foreach (var token in tokens)
            {
                if (_cache.TryGetValue(token, out var tokenSynonyms))
                {
                    foreach (var s in tokenSynonyms)
                    {
                        expanded.Add(s);
                    }
                }
            }

            return expanded.Where(s => !string.IsNullOrWhiteSpace(s)).Distinct().ToList();
        }

        public async Task<List<SearchSynonym>> GetAllSynonymsAsync()
        {
            await EnsureInitializedAsync();
            return await _dbContext.SearchSynonyms.OrderBy(s => s.Keyword).ToListAsync();
        }

        public async Task<SearchSynonym> AddSynonymAsync(string keyword, string synonyms)
        {
            await EnsureInitializedAsync();

            var normalizedKeyword = keyword.Trim().ToLower();
            var existing = await _dbContext.SearchSynonyms
                .FirstOrDefaultAsync(s => s.Keyword.ToLower() == normalizedKeyword);

            if (existing != null)
            {
                existing.Synonyms = synonyms.Trim().ToLower();
                existing.IsActive = true;
                await _dbContext.SaveChangesAsync();
                await RefreshCacheInternalAsync();
                return existing;
            }

            var entry = new SearchSynonym
            {
                Keyword = normalizedKeyword,
                Synonyms = synonyms.Trim().ToLower(),
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };

            _dbContext.SearchSynonyms.Add(entry);
            await _dbContext.SaveChangesAsync();
            await RefreshCacheInternalAsync();
            return entry;
        }

        public async Task<SearchSynonym?> UpdateSynonymAsync(int id, string keyword, string synonyms, bool isActive)
        {
            await EnsureInitializedAsync();

            var existing = await _dbContext.SearchSynonyms.FindAsync(id);
            if (existing == null) return null;

            existing.Keyword = keyword.Trim().ToLower();
            existing.Synonyms = synonyms.Trim().ToLower();
            existing.IsActive = isActive;

            await _dbContext.SaveChangesAsync();
            await RefreshCacheInternalAsync();
            return existing;
        }

        public async Task<bool> DeleteSynonymAsync(int id)
        {
            await EnsureInitializedAsync();

            var existing = await _dbContext.SearchSynonyms.FindAsync(id);
            if (existing == null) return false;

            _dbContext.SearchSynonyms.Remove(existing);
            await _dbContext.SaveChangesAsync();
            await RefreshCacheInternalAsync();
            return true;
        }
    }
}
