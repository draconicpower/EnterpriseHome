using BulkImportRestaurant.Data;
using BulkImportRestaurant.Models;
using Microsoft.EntityFrameworkCore;

namespace BulkImportRestaurant.Repositories
{
    public class ItemsDbRepository : IItemsRepository
    {
        private readonly ApplicationDbContext _context;
        private readonly IConfiguration _configuration;

        public ItemsDbRepository(ApplicationDbContext context, IConfiguration configuration)
        {
            _context = context;
            _configuration = configuration;
        }

        public async Task<List<IItemValidating>> GetAllAsync()
        {
            var items = new List<IItemValidating>();
            items.AddRange(await _context.Restaurants.Include(r => r.MenuItems).ToListAsync());
            items.AddRange(await _context.MenuItems.Include(m => m.Restaurant).ToListAsync());
            return items;
        }

        public async Task<List<IItemValidating>> GetApprovedAsync()
        {
            var items = new List<IItemValidating>();
            items.AddRange(await _context.Restaurants.Where(r => r.IsApproved).Include(r => r.MenuItems).ToListAsync());
            items.AddRange(await _context.MenuItems.Where(m => m.IsApproved).Include(m => m.Restaurant).ToListAsync());
            return items;
        }

        public async Task<List<IItemValidating>> GetPendingAsync()
        {
            var items = new List<IItemValidating>();
            items.AddRange(await _context.Restaurants.Where(r => !r.IsApproved).ToListAsync());
            items.AddRange(await _context.MenuItems.Where(m => !m.IsApproved).Include(m => m.Restaurant).ToListAsync());
            return items;
        }

        public async Task<List<IItemValidating>> GetPendingForUserAsync(string userEmail, bool isSiteAdmin)
        {
            var items = new List<IItemValidating>();
            
            if (isSiteAdmin)
            {
                items.AddRange(await _context.Restaurants.Where(r => !r.IsApproved).ToListAsync());
            }
            else
            {
                var ownedRestaurants = await _context.Restaurants
                    .Where(r => r.OwnerEmailAddress == userEmail)
                    .ToListAsync();
                items.AddRange(ownedRestaurants.Where(r => !r.IsApproved));
                
                var restaurantIds = ownedRestaurants.Select(r => r.Id).ToList();
                items.AddRange(await _context.MenuItems
                    .Where(m => !m.IsApproved && restaurantIds.Contains(m.RestaurantId))
                    .Include(m => m.Restaurant)
                    .ToListAsync());
            }
            
            return items;
        }

        public async Task SaveAsync(List<IItemValidating> items)
        {
            var restaurants = items.OfType<Restaurant>().ToList();
            var menuItems = items.OfType<MenuItem>().ToList();
            
            // Save restaurants first
            foreach (var restaurant in restaurants)
            {
                if (restaurant.Id == 0) // New restaurant
                {
                    _context.Restaurants.Add(restaurant);
                }
                else
                {
                    _context.Restaurants.Update(restaurant);
                }
            }
            
            await _context.SaveChangesAsync();
            
            // Now save menu items and link them to restaurants
            foreach (var menuItem in menuItems)
            {
                // Find restaurant by external ID if RestaurantId is 0
                if (menuItem.RestaurantId == 0 && menuItem.Restaurant == null)
                {
                    // This would need to be handled by storing external ID mapping
                    // For now, skip items without proper restaurant link
                    continue;
                }
                
                if (menuItem.Id == Guid.Empty)
                {
                    menuItem.Id = Guid.NewGuid();
                }
                
                var existingItem = await _context.MenuItems.FindAsync(menuItem.Id);
                if (existingItem == null)
                {
                    _context.MenuItems.Add(menuItem);
                }
                else
                {
                    _context.MenuItems.Update(menuItem);
                }
            }
            
            await _context.SaveChangesAsync();
        }

        public async Task ApproveAsync(string id, string itemType)
        {
            if (itemType == "restaurant")
            {
                var restaurant = await _context.Restaurants.FirstOrDefaultAsync(r => r.ExternalId == id);
                if (restaurant != null)
                {
                    restaurant.IsApproved = true;
                    await _context.SaveChangesAsync();
                }
            }
            else if (itemType == "menuitem")
            {
                var menuItem = await _context.MenuItems.FirstOrDefaultAsync(m => m.ExternalId == id);
                if (menuItem != null)
                {
                    menuItem.IsApproved = true;
                    await _context.SaveChangesAsync();
                }
            }
        }

        public Task ClearAsync()
        {
            // This might not be needed for DB repository
            // Or could be used to clear all pending items
            return Task.CompletedTask;
        }

        public async Task<IItemValidating?> GetByIdAsync(string id, string itemType)
        {
            if (itemType == "restaurant")
            {
                return await _context.Restaurants.FirstOrDefaultAsync(r => r.ExternalId == id);
            }
            else if (itemType == "menuitem")
            {
                return await _context.MenuItems.Include(m => m.Restaurant).FirstOrDefaultAsync(m => m.ExternalId == id);
            }
            
            return null;
        }
    }
}
