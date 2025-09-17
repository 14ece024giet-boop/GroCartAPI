using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GroCartAPI.Models.ProCatBranOrdAddPay
{
    // User-specific address info (room, phone, recipient name)
    public class UserAddress
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public string UserId { get; set; }  // Link to the user
       
        [Required]
        [MaxLength(50)]
        public string PhoneNumber { get; set; }

        [Required]
        [MaxLength(50)]
        public string RoomNumber { get; set; }

        public string AdditionalInfo { get; set; }

        [Required]
        public int DeliveryPointId { get; set; }  // Link to the delivery point

        [ForeignKey("DeliveryPointId")]
        public DeliveryPointAddress DeliveryPointAddress { get; set; }

    }

}
