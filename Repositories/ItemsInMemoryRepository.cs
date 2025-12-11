using BulkImportRestaurant.Models;
using Microsoft.Extensions.Caching.Memory;

namespace BulkImportRestaurant.Repositories
{
    public class ItemsInMemoryRepository : IItemsRepository
    {
        private readonly IMemoryCache _memoryCache;
        private const string CACHE_KEY = "BulkImportItems";

        public ItemsInMemoryRepository(IMemoryCache memoryCache)
        {
            _memoryCache = memoryCache;
        }

        public Task<List<IItemValidating>> GetAllAsync()
        {
            if (_memoryCache.TryGetValue(CACHE_KEY, out List<IItemValidating>? items))
            {
                return Task.FromResult(items ?? new List<IItemValidating>());
            }
            return Task.FromResult(new List<IItemValidating>());
        }

        public async Task<List<IItemValidating>> GetApprovedAsync()
        {
            var items = await GetAllAsync();
            return items.Where(i =>
            {
                if (i is Restaurant r) return r.IsApproved;
                if (i is MenuItem m) return m.IsApproved;
                return false;
            }).ToList();
        }

        public async Task<List<IItemValidating>> GetPendingAsync()
        {
            var items = await GetAllAsync();
            return items.Where(i =>
            {
                if (i is Restaurant r) return !r.IsApproved;
                if (i is MenuItem m) return !m.IsApproved;
                return false;
            }).ToList();
        }

        public async Task<List<IItemValidating>> GetPendingForUserAsync(string userEmail, bool isSiteAdmin)
        {
            var items = await GetPendingAsync();
            return items.Where(i => i.GetValidators().Contains(userEmail)).ToList();
        }

        public Task SaveAsync(List<IItemValidating> items)
        {
            _memoryCache.Set(CACHE_KEY, items, TimeSpan.FromHours(2));
            return Task.CompletedTask;
        }

        public async Task ApproveAsync(string id, string itemType)
        {
            var items = await GetAllAsync();
            
            if (itemType == "restaurant")
            {
                var restaurant = items.OfType<Restaurant>().FirstOrDefault(r => r.ExternalId == id);
                if (restaurant != null)
                {
                    restaurant.IsApproved = true;
                }
            }
            else if (itemType == "menuitem")
            {
                var menuItem = items.OfType<MenuItem>().FirstOrDefault(m => m.ExternalId == id);
                if (menuItem != null)
                {
                    menuItem.IsApproved = true;
                }
            }
            
            await SaveAsync(items);
        }

        public Task ClearAsync()
        {
            _memoryCache.Remove(CACHE_KEY);
            return Task.CompletedTask;
        }

        public async Task<IItemValidating?> GetByIdAsync(string id, string itemType)
        {
            var items = await GetAllAsync();
            
            if (itemType == "restaurant")
            {
                return items.OfType<Restaurant>().FirstOrDefault(r => r.ExternalId == id);
            }
            else if (itemType == "menuitem")
            {
                return items.OfType<MenuItem>().FirstOrDefault(m => m.ExternalId == id);
            }
            
            return null;
        }
    }
}
