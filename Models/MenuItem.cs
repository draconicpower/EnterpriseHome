using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BulkImportRestaurant.Models
{
    public class MenuItem : IItemValidating
    {
        [Key]
        public Guid Id { get; set; } = Guid.NewGuid();

        [Required]
        [StringLength(200)]
        public string Title { get; set; } = string.Empty;

        [Required]
        [Column(TypeName = "decimal(18,2)")]
        public decimal Price { get; set; }

        [StringLength(10)]
        public string? Currency { get; set; }

        [Required]
        [StringLength(50)]
        public string ExternalId { get; set; } = string.Empty;

        [Required]
        public int RestaurantId { get; set; }

        [Required]
        public bool IsApproved { get; set; } = false;

        [StringLength(500)]
        public string? ImageUrl { get; set; }

        // Navigation property
        [ForeignKey("RestaurantId")]
        public virtual Restaurant? Restaurant { get; set; }

        public List<string> GetValidators()
        {
            // Restaurant owner's email
            if (Restaurant != null)
            {
                return new List<string> { Restaurant.OwnerEmailAddress };
            }
            return new List<string>();
        }

        public string GetCardPartial()
        {
            return "_MenuItemRow";
        }
    }
}
