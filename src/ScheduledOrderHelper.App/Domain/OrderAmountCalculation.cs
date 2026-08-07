namespace ScheduledOrderHelper.App.Domain;

public static class OrderAmountCalculation
{
    public static bool TryCreate(decimal unitPrice, int quantity, out decimal amount)
    {
        amount = 0m;
        if (unitPrice <= 0m || quantity <= 0)
        {
            return false;
        }

        try
        {
            amount = checked(unitPrice * quantity);
            return amount > 0m;
        }
        catch (OverflowException)
        {
            amount = 0m;
            return false;
        }
    }
}
