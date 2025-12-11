using BulkImportRestaurant.Models;
using System.Text.Json;

namespace BulkImportRestaurant.Factories
{
    public class ImportItemFactory
    {
        public static List<IItemValidating> Create(string json)
        {
            var items = new List<IItemValidating>();
            
            using (JsonDocument document = JsonDocument.Parse(json))
            {
                var root = document.RootElement;
                
                foreach (var element in root.EnumerateArray())
                {
                    var type = element.GetProperty("type").GetString();
                    
                    if (type == "restaurant")
                    {
                        var restaurant = new Restaurant
                        {
                            ExternalId = element.GetProperty("id").GetString() ?? "",
                            Name = element.GetProperty("name").GetString() ?? "",
                            Description = element.TryGetProperty("description", out var desc) ? desc.GetString() : null,
                            OwnerEmailAddress = element.GetProperty("ownerEmailAddress").GetString() ?? "",
                            Address = element.TryGetProperty("address", out var addr) ? addr.GetString() : null,
                            Phone = element.TryGetProperty("phone", out var phone) ? phone.GetString() : null,
                            IsApproved = false
                        };
                        items.Add(restaurant);
                    }
                    else if (type == "menuItem")
                    {
                        var menuItem = new MenuItem
                        {
                            Id = Guid.NewGuid(),
                            ExternalId = element.GetProperty("id").GetString() ?? "",
                            Title = element.GetProperty("title").GetString() ?? "",
                            Price = element.GetProperty("price").GetDecimal(),
                            Currency = element.TryGetProperty("currency", out var curr) ? curr.GetString() : "EUR",
                            IsApproved = false
                        };
                        
                        // Store the restaurant external ID temporarily (we'll link it later)
                        var restaurantIdProp = element.GetProperty("restaurantId");
                        if (restaurantIdProp.ValueKind == JsonValueKind.Undefined)
                        {
                            // Try with space in property name as per JSON sample
                            if (element.TryGetProperty(" restaurantId ", out var restaurantIdWithSpace))
                            {
                                // We'll need to store this and resolve it later
                                // For now, we store it as metadata
                            }
                        }
                        
                        items.Add(menuItem);
                    }
                }
            }
            
            return items;
        }
        
        public static List<IItemValidating> CreateWithLinkedData(string json)
        {
            var items = new List<IItemValidating>();
            var restaurants = new Dictionary<string, Restaurant>();
            var menuItems = new List<(MenuItem item, string restaurantExternalId)>();
            
            using (JsonDocument document = JsonDocument.Parse(json))
            {
                var root = document.RootElement;
                
                // First pass: create restaurants
                foreach (var element in root.EnumerateArray())
                {
                    var type = element.GetProperty("type").GetString();
                    
                    if (type == "restaurant")
                    {
                        var restaurant = new Restaurant
                        {
                            ExternalId = element.GetProperty("id").GetString() ?? "",
                            Name = element.GetProperty("name").GetString() ?? "",
                            Description = element.TryGetProperty("description", out var desc) ? desc.GetString() : null,
                            OwnerEmailAddress = element.GetProperty("ownerEmailAddress").GetString() ?? "",
                            Address = element.TryGetProperty("address", out var addr) ? addr.GetString() : null,
                            Phone = element.TryGetProperty("phone", out var phone) ? phone.GetString() : null,
                            IsApproved = false
                        };
                        restaurants[restaurant.ExternalId] = restaurant;
                        items.Add(restaurant);
                    }
                }
                
                // Second pass: create menu items
                foreach (var element in root.EnumerateArray())
                {
                    var type = element.GetProperty("type").GetString();
                    
                    if (type == "menuItem")
                    {
                        var menuItem = new MenuItem
                        {
                            Id = Guid.NewGuid(),
                            ExternalId = element.GetProperty("id").GetString() ?? "",
                            Title = element.GetProperty("title").GetString() ?? "",
                            Price = element.GetProperty("price").GetDecimal(),
                            Currency = element.TryGetProperty("currency", out var curr) ? curr.GetString() : "EUR",
                            IsApproved = false
                        };
                        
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
                        
                        if (!string.IsNullOrEmpty(restaurantExternalId))
                        {
                            menuItems.Add((menuItem, restaurantExternalId));
                        }
                        
                        items.Add(menuItem);
                    }
                }
            }
            
            // Link menu items to restaurants (will be done in repository when saving)
            return items;
        }
    }
}
