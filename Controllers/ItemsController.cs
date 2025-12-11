using BulkImportRestaurant.Filters;
using BulkImportRestaurant.Models;
using BulkImportRestaurant.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace BulkImportRestaurant.Controllers
{
    public class ItemsController : Controller
    {
        private readonly IConfiguration _configuration;

        public ItemsController(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        public async Task<IActionResult> Index(
            [FromKeyedServices("Database")] IItemsRepository dbRepo,
            string? view = "card")
        {
            var items = await dbRepo.GetApprovedAsync();
            
            // Filter only restaurants for main catalog
            var restaurants = items.OfType<Restaurant>().ToList();
            
            ViewBag.ViewMode = view;
            return View("Catalog", restaurants.Cast<IItemValidating>().ToList());
        }

        public async Task<IActionResult> Catalog(
            [FromKeyedServices("Database")] IItemsRepository dbRepo,
            string? type = "restaurant",
            int? restaurantId = null,
            string? view = "card")
        {
            List<IItemValidating> items;
            
            if (type == "menuitem" && restaurantId.HasValue)
            {
                // Get menu items for specific restaurant
                var allItems = await dbRepo.GetApprovedAsync();
                items = allItems.OfType<MenuItem>()
                    .Where(m => m.RestaurantId == restaurantId.Value)
                    .Cast<IItemValidating>()
                    .ToList();
                
                ViewBag.ViewMode = "list";
                ViewBag.RestaurantId = restaurantId;
            }
            else
            {
                // Get all restaurants
                var allItems = await dbRepo.GetApprovedAsync();
                items = allItems.OfType<Restaurant>().Cast<IItemValidating>().ToList();
                ViewBag.ViewMode = view ?? "card";
            }
            
            ViewBag.ItemType = type;
            return View("Catalog", items);
        }

        [Authorize]
        public async Task<IActionResult> Verification(
            [FromKeyedServices("Database")] IItemsRepository dbRepo)
        {
            var userEmail = User.FindFirst(ClaimTypes.Email)?.Value;
            if (string.IsNullOrEmpty(userEmail))
            {
                return Unauthorized();
            }

            var siteAdminEmail = _configuration["SiteAdminEmail"];
            var isSiteAdmin = userEmail == siteAdminEmail;
            
            var pendingItems = await dbRepo.GetPendingForUserAsync(userEmail, isSiteAdmin);
            
            ViewBag.IsSiteAdmin = isSiteAdmin;
            ViewBag.UserEmail = userEmail;
            ViewBag.ViewMode = "approval";
            
            return View("Catalog", pendingItems);
        }

        [Authorize]
        [ServiceFilter(typeof(ValidatorAuthorizationFilter))]
        [HttpPost]
        public async Task<IActionResult> Approve(
            [FromKeyedServices("Database")] IItemsRepository dbRepo,
            string[] ids,
            string type)
        {
            try
            {
                foreach (var id in ids)
                {
                    await dbRepo.ApproveAsync(id, type);
                }
                
                TempData["Success"] = $"Successfully approved {ids.Length} item(s).";
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"Error approving items: {ex.Message}";
            }
            
            return RedirectToAction(nameof(Verification));
        }
    }
}
