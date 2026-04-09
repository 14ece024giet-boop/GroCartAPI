namespace GroCartAPI.Models.ProCatBranOrdAddPay
{
    public class VerifyOrderOtpRequest
    {
        public int OrderId { get; set; }
        public string OtpCode { get; set; }
    }
}
