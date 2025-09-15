using System.ComponentModel.DataAnnotations;

namespace GroCartAPI.Models.ProCatBranOrdAddPay
{
    public class CategoryCreateDto
    {
        [Required]
        public string Name { get; set; }
    }
}
