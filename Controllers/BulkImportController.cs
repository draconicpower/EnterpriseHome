using BulkImportRestaurant.Factories;
using BulkImportRestaurant.Models;
using BulkImportRestaurant.Repositories;
using Microsoft.AspNetCore.Mvc;
using System.IO.Compression;
using System.Text;
using System.Text.Json;

namespace BulkImportRestaurant.Controllers
{
    public class BulkImportController : Controller
    {
        private readonly IConfiguration _configuration;
        private readonly IWebHostEnvironment _environment;

        public BulkImportController(IConfiguration configuration, IWebHostEnvironment environment)
        {
            _configuration = configuration;
            _environment = environment;
        }

        public IActionResult Index()
        {
            return View();
        }

        [HttpPost]
        public async Task<IActionResult> BulkImport(IFormFile? jsonFile, string? jsonContent,
            [FromKeyedServices("InMemory")] IItemsRepository inMemoryRepo)
        {
            try
            {
                string json;
                
                if (jsonFile != null && jsonFile.Length > 0)
                {
                    using (var reader = new StreamReader(jsonFile.OpenReadStream()))
                    {
                        json = await reader.ReadToEndAsync();
                    }
                }
                else if (!string.IsNullOrEmpty(jsonContent))
                {
                    json = jsonContent;
                }
                else
                {
                    TempData["Error"] = "Please provide a JSON file or paste JSON content.";
                    return RedirectToAction(nameof(Index));
                }

                // Parse JSON and create items using Factory
                var items = ImportItemFactory.Create(json);
                
                // Store the raw JSON for later processing
                TempData["ImportJson"] = json;
                
                // Store items in memory cache
                await inMemoryRepo.SaveAsync(items);
                
                // Generate ZIP file with default images
                var zipBytes = GenerateDefaultImagesZip(items);
                
                // Store ZIP in temp location
                var tempZipPath = Path.Combine(Path.GetTempPath(), $"default-images-{Guid.NewGuid()}.zip");
                await System.IO.File.WriteAllBytesAsync(tempZipPath, zipBytes);
                TempData["ZipPath"] = tempZipPath;
                
                ViewBag.Items = items;
                ViewBag.ZipReady = true;
                
                return View("Preview", items);
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"Error processing import: {ex.Message}";
                return RedirectToAction(nameof(Index));
            }
        }

        public IActionResult DownloadZip()
        {
            var zipPath = TempData["ZipPath"]?.ToString();
            if (string.IsNullOrEmpty(zipPath) || !System.IO.File.Exists(zipPath))
            {
                return NotFound("ZIP file not found. Please import data first.");
            }

            var bytes = System.IO.File.ReadAllBytes(zipPath);
            return File(bytes, "application/zip", "default-images.zip");
        }

        [HttpPost]
        public async Task<IActionResult> Commit(IFormFile? imagesZip,
            [FromKeyedServices("InMemory")] IItemsRepository inMemoryRepo,
            [FromKeyedServices("Database")] IItemsRepository dbRepo)
        {
            try
            {
                // Get items from memory
                var items = await inMemoryRepo.GetAllAsync();
                
                if (!items.Any())
                {
                    TempData["Error"] = "No items found in memory. Please import data first.";
                    return RedirectToAction(nameof(Index));
                }

                // Process uploaded ZIP with images
                if (imagesZip != null && imagesZip.Length > 0)
                {
                    await ProcessImagesZip(imagesZip, items);
                }

                // Re-parse JSON to properly link restaurants and menu items
                var json = TempData["ImportJson"]?.ToString();
                if (!string.IsNullOrEmpty(json))
                {
                    await LinkMenuItemsToRestaurants(json, items);
                }

                // Save to database
                await dbRepo.SaveAsync(items);
                
                // Clear memory cache
                await inMemoryRepo.ClearAsync();
                
                TempData["Success"] = $"Successfully imported {items.Count} items.";
                return RedirectToAction("Index", "Items");
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"Error committing import: {ex.Message}";
                return RedirectToAction(nameof(Index));
            }
        }

        private byte[] GenerateDefaultImagesZip(List<IItemValidating> items)
        {
            using (var memoryStream = new MemoryStream())
            {
                using (var archive = new ZipArchive(memoryStream, ZipArchiveMode.Create, true))
                {
                    foreach (var item in items)
                    {
                        string folderId;
                        if (item is Restaurant restaurant)
                        {
                            folderId = restaurant.ExternalId;
                        }
                        else if (item is MenuItem menuItem)
                        {
                            folderId = menuItem.ExternalId;
                        }
                        else
                        {
                            continue;
                        }

                        // Create folder entry and default.jpg
                        var entry = archive.CreateEntry($"{folderId}/default.jpg");
                        
                        using (var entryStream = entry.Open())
                        {
                            // Generate a simple default image (1x1 pixel placeholder)
                            var defaultImageBytes = GenerateDefaultImage();
                            entryStream.Write(defaultImageBytes, 0, defaultImageBytes.Length);
                        }
                    }
                }
                
                return memoryStream.ToArray();
            }
        }

        private byte[] GenerateDefaultImage()
        {
            // Simple 1x1 transparent PNG
            return Convert.FromBase64String(
                "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");
        }

        private async Task ProcessImagesZip(IFormFile zipFile, List<IItemValidating> items)
        {
            var uploadsFolder = Path.Combine(_environment.WebRootPath, "uploads", "items");
            Directory.CreateDirectory(uploadsFolder);

            using (var stream = zipFile.OpenReadStream())
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Read))
            {
                foreach (var entry in archive.Entries)
                {
                    if (entry.FullName.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) ||
                        entry.FullName.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase) ||
                        entry.FullName.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                    {
                        // Extract folder name (item ID)
                        var parts = entry.FullName.Split('/');
                        if (parts.Length >= 2)
                        {
                            var itemExternalId = parts[0];
                            var fileName = parts[^1];
                            
                            // Generate unique filename
                            var uniqueFileName = $"{itemExternalId}_{Guid.NewGuid()}{Path.GetExtension(fileName)}";
                            var filePath = Path.Combine(uploadsFolder, uniqueFileName);
                            
                            // Extract file
                            using (var fileStream = new FileStream(filePath, FileMode.Create))
                            {
                                using (var entryStream = entry.Open())
                                {
                                    await entryStream.CopyToAsync(fileStream);
                                }
                            }
                            
                            // Update item with image path
                            var item = items.FirstOrDefault(i =>
                            {
                                if (i is Restaurant r) return r.ExternalId == itemExternalId;
                                if (i is MenuItem m) return m.ExternalId == itemExternalId;
                                return false;
                            });
                            
                            if (item != null)
                            {
                                var relativePath = $"/uploads/items/{uniqueFileName}";
                                if (item is Restaurant restaurant)
                                {
                                    restaurant.ImageUrl = relativePath;
                                }
                                else if (item is MenuItem menuItem)
                                {
                                    menuItem.ImageUrl = relativePath;
                                }
                            }
                        }
                    }
                }
            }
        }

        private Task LinkMenuItemsToRestaurants(string json, List<IItemValidating> items)
        {
            var restaurants = items.OfType<Restaurant>().ToList();
            var menuItems = items.OfType<MenuItem>().ToList();
            var restaurantMap = new Dictionary<string, Restaurant>();
            
            // Build restaurant map by external ID
            foreach (var restaurant in restaurants)
            {
                restaurantMap[restaurant.ExternalId] = restaurant;
            }
            
            // Parse JSON again to get restaurant links
            using (JsonDocument document = JsonDocument.Parse(json))
            {
                var root = document.RootElement;
                
                foreach (var element in root.EnumerateArray())
                {
                    var type = element.GetProperty("type").GetString();
                    
                    if (type == "menuItem")
                    {
                        var externalId = element.GetProperty("id").GetString();
                        var menuItem = menuItems.FirstOrDefault(m => m.ExternalId == externalId);
                        
                        if (menuItem != null)
                        {
                            // Get restaurant ID (handle both with and without spaces)
                            string? restaurantExternalId = null;
                            if (element.TryGetProperty("restaurantId", out var restId))
                            {
                                restaurantExternalId = restId.GetString();
                            }
                            else if (element.TryGetProperty(" restaurantId ", out var restIdWithSpace))
                            {
                                restaurantExternalId = restIdWithSpace.GetString()?.Trim();
                            }
                            
                            if (!string.IsNullOrEmpty(restaurantExternalId) && 
                                restaurantMap.TryGetValue(restaurantExternalId, out var restaurant))
                            {
                                menuItem.Restaurant = restaurant;
                                menuItem.RestaurantId = restaurant.Id;
                            }
                        }
                    }
                }
            }
            
            return Task.CompletedTask;
        }
    }
}
