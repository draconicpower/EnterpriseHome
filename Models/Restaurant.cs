using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BulkImportRestaurant.Models
{
    public class Restaurant : IItemValidating
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [Required]
        [StringLength(200)]
        public string Name { get; set; } = string.Empty;

        [StringLength(500)]
        public string? Description { get; set; }

        [Required]
        [EmailAddress]
        [StringLength(100)]
        public string OwnerEmailAddress { get; set; } = string.Empty;

        [StringLength(300)]
        public string? Address { get; set; }

        [Phone]
        [StringLength(20)]
        public string? Phone { get; set; }

        [Required]
        [StringLength(50)]
        public string ExternalId { get; set; } = string.Empty;

        [Required]
        public bool IsApproved { get; set; } = false;

        [StringLength(500)]
        public string? ImageUrl { get; set; }

        // Navigation property
        public virtual ICollection<MenuItem> MenuItems { get; set; } = new List<MenuItem>();

        public List<string> GetValidators()
        {
            // Site admin email from configuration
            var siteAdminEmail = "admin@bulkimport.com"; // This should be read from config
            return new List<string> { siteAdminEmail };
        }

        public string GetCardPartial()
        {
            return "_RestaurantCard";
        }
    }
}
