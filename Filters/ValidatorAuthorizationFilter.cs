using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using BulkImportRestaurant.Models;
using BulkImportRestaurant.Repositories;
using System.Security.Claims;
using System.Linq;

namespace BulkImportRestaurant.Filters
{
    public class ValidatorAuthorizationFilter : IAsyncActionFilter
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly IConfiguration _configuration;

        public ValidatorAuthorizationFilter(IServiceProvider serviceProvider, IConfiguration configuration)
        {
            _serviceProvider = serviceProvider;
            _configuration = configuration;
        }

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            // Get user email
            var userEmail = context.HttpContext.User.FindFirst(ClaimTypes.Email)?.Value;
            if (string.IsNullOrEmpty(userEmail))
            {
                context.Result = new ForbidResult();
                return;
            }

            var siteAdminEmail = _configuration["SiteAdminEmail"] ?? string.Empty;
            var isSiteAdmin = userEmail.Equals(siteAdminEmail, StringComparison.OrdinalIgnoreCase);

            // Get ids and type from action arguments, then fall back to form/query
            var itemType = context.ActionArguments.TryGetValue("type", out var typeObj) ? typeObj as string : null;
            if (string.IsNullOrWhiteSpace(itemType))
            {
                itemType = context.HttpContext.Request.Form["type"].FirstOrDefault()
                           ?? context.HttpContext.Request.Query["type"].FirstOrDefault();
            }

            // Collect all ids being approved
            IEnumerable<string> ids = Enumerable.Empty<string>();
            if (context.ActionArguments.TryGetValue("ids", out var idsObj) && idsObj is string[] arr)
            {
                ids = arr.Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s!);
            }
            else if (!string.IsNullOrWhiteSpace(context.HttpContext.Request.Form["ids"].FirstOrDefault()))
            {
                ids = context.HttpContext.Request.Form["ids"].ToArray().Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s!);
            }
            else if (!string.IsNullOrWhiteSpace(context.HttpContext.Request.Query["ids"].FirstOrDefault()))
            {
                ids = context.HttpContext.Request.Query["ids"].ToArray().Where(s => !string.IsNullOrWhiteSpace(s)).Select(s => s!);
            }
            else if (!string.IsNullOrWhiteSpace(context.HttpContext.Request.Query["id"].FirstOrDefault()))
            {
                var singleId = context.HttpContext.Request.Query["id"].FirstOrDefault();
                ids = string.IsNullOrWhiteSpace(singleId) ? Enumerable.Empty<string>() : new[] { singleId };
            }

            if (string.IsNullOrWhiteSpace(itemType) || !ids.Any())
            {
                context.Result = new ForbidResult();
                return;
            }

            // Get repository and check validators for each id
            using (var scope = _serviceProvider.CreateScope())
            {
                var dbRepo = scope.ServiceProvider.GetRequiredKeyedService<IItemsRepository>("Database");

                foreach (var id in ids)
                {
                    var item = await dbRepo.GetByIdAsync(id, itemType);
                    if (item == null)
                    {
                        context.Result = new NotFoundResult();
                        return;
                    }

                    if (isSiteAdmin)
                    {
                        continue; // site admin can approve anything
                    }

                    var validators = item.GetValidators();
                    if (!validators.Any(v => v.Equals(userEmail, StringComparison.OrdinalIgnoreCase)))
                    {
                        context.Result = new ForbidResult();
                        return;
                    }
                }
            }

            await next();
        }
    }
}
