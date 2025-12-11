using BulkImportRestaurant.Models;

namespace BulkImportRestaurant.Repositories
{
    public interface IItemsRepository
    {
        Task<List<IItemValidating>> GetAllAsync();
        Task<List<IItemValidating>> GetApprovedAsync();
        Task<List<IItemValidating>> GetPendingAsync();
        Task<List<IItemValidating>> GetPendingForUserAsync(string userEmail, bool isSiteAdmin);
        Task SaveAsync(List<IItemValidating> items);
        Task ApproveAsync(string id, string itemType);
        Task ClearAsync();
        Task<IItemValidating?> GetByIdAsync(string id, string itemType);
    }
}
