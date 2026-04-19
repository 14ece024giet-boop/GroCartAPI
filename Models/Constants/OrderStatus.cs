namespace GroCartAPI.Models.Constants
{
    public enum OrderStatus
    {
        StoreConfirmation = 0,
        StoreReady = 1,
        OnTheWay = 2,
        Completed = 3,
        CanceledByUser = 4,
        CanceledByStore = 5,
        ReturnByUser = 6,
        Paid = 7,
        COD = 8,
    }
}
