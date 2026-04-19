using System.ComponentModel.DataAnnotations;

namespace GroCartAPI.Models.ProCatBranOrdAddPay
{
    public class BrandCreateDto
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public string Name { get; set; }
    }
}
