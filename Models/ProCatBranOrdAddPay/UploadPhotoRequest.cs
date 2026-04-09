using Microsoft.AspNetCore.Mvc;

namespace GroCartAPI.Models.ProCatBranOrdAddPay
{
    public class UploadPhotoRequest
    {
        [FromForm(Name = "orderId")]
        public int OrderId { get; set; }

        [FromForm(Name = "photo")]
        public IFormFile Photo { get; set; }
    }
}
