using System.ComponentModel.DataAnnotations;

namespace GroCartAPI.Models.ProCatBranOrdAddPay
{
    public class CategoryCreateDto
    {
        [Required]
        public string Name { get; set; } = string.Empty;
        public int? SectionId { get; set; }
    }
}
