namespace SmartParkingApi.DTOs;

public class ParkingHistoryResponseDto
{
    public int Id { get; set; }
    public string LicensePlate { get; set; } = string.Empty;
    public string VehicleType { get; set;  } = string.Empty;
    public DateTime EntryTime { get; set; }
    public DateTime ExitTime { get; set; }
    public decimal HourlyRate { get; set; }
    public decimal TotalFee { get; set; }
}