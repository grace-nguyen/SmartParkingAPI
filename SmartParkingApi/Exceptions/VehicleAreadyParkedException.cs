namespace SmartParkingApi.Exceptions;

public class VehicleAlreadyParkedException : Exception
{
    public VehicleAlreadyParkedException(string licensePlate)
        :base($"Vehicle with license plate {licensePlate} is already parked.")
    {
        
    }
}