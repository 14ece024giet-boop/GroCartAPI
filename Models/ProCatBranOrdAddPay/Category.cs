using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GroCartAPI.Models.ProCatBranOrdAddPay
{
    public enum CategoryProfileType
    {
        FreshDairy = 1,
        EdibleOils = 2,
        DryStaples = 3,
        FastFMCG = 4,
        PersonalCare = 5,
        HouseholdCleaning = 6,
        FreshProduce = 7,
        FrozenFoods = 8,
        SpecialtyCare = 9,
        DefaultGeneralFMCG = 10
    }

    public class Category
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public string Name { get; set; } = string.Empty;

        [ForeignKey(nameof(Section))]
        public int? SectionId { get; set; }
        public Section? Section { get; set; }

        public CategoryProfileType ProfileType { get; set; } = CategoryProfileType.DefaultGeneralFMCG;

        [Column(TypeName = "decimal(5,2)")]
        public decimal MinMarginPercent { get; set; } = 3.00m;

        [Column(TypeName = "decimal(5,2)")]
        public decimal TargetMarginPercent { get; set; } = 6.00m;

        [Column(TypeName = "decimal(5,2)")]
        public decimal HighMarginPercent { get; set; } = 12.00m;

        // Navigation property
        public ICollection<Product> Products { get; set; } = new List<Product>();
    }
}