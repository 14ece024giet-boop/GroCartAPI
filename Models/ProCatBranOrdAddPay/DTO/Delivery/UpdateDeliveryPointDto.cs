using System.ComponentModel.DataAnnotations;

namespace GroCartAPI.Models.ProCatBranOrdAddPay.DTO.Delivery
{
    public class UpdateDeliveryPointDto
    {
        [Required]
        public string Name { get; set; }

        [Required]
        public string Address { get; set; }
    }
}
