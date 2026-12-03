using Microsoft.EntityFrameworkCore;
using SmartParkingApi.Data;
using SmartParkingApi.Models;
using SmartParkingApi.Exceptions;

namespace SmartParkingApi.Services;

public class ParkingService : IParkingService
{
  private readonly ApplicationDbContext _context;

  public ParkingService(ApplicationDbContext context)
  {
    _context = context;
  }

  public async Task<List<Vehicle>> GetVehiclesAsync()
  {
    return await _context.Vehicles.ToListAsync();
  }

  public async Task AddVehicleAsync(Vehicle vehicle)
  {
    // Check if the vehicle is already parked
    var vehicleExits = await _context.Vehicles
      .AnyAsync(v => v.LicensePlate == vehicle.LicensePlate);

    if (vehicleExits)
    {
      throw new VehicleAlreadyParkedException(
        vehicle.LicensePlate
      );
    }
    
    var parkingSession = new ParkingSession
    {
      LicensePlate = vehicle.LicensePlate,
      VehicleType = vehicle.GetType().Name,
      EntryTime = vehicle.EntryTime,
      HourlyRate = vehicle.HourlyRate,
      ExitTime = null,
      TotalFee = null
    };
    
    _context.Vehicles.Add(vehicle);
    _context.ParkingSessions.Add(parkingSession);

    await _context.SaveChangesAsync();
  }

  public async Task<ParkingSession?> CheckoutVehicleAsync(string licensePlate)
  {
    var vehicle = await _context.Vehicles
      .FirstOrDefaultAsync(v =>
        v.LicensePlate.ToLower() == licensePlate.ToLower());

    if (vehicle == null) return null;

    var parkingSession = await _context.ParkingSessions
      .FirstOrDefaultAsync(s =>
        s.LicensePlate == vehicle.LicensePlate &&
        s.ExitTime == null);

    if (parkingSession == null)
    {
      throw new InvalidOperationException(
        "Active parking session not found.");
    }

    var exitTime = DateTime.Now;

    parkingSession.ExitTime = exitTime;
    parkingSession.TotalFee = vehicle.CalculateParkingFee(exitTime);
    _context.Vehicles.Remove(vehicle);

    await _context.SaveChangesAsync();

    return parkingSession;
  }

  public async Task<List<ParkingSession>> GetParkingHistoryAsync()
  {
    return await _context.ParkingSessions
      .AsNoTracking()
      .Where(s => s.ExitTime != null && s.TotalFee != null)
      .OrderByDescending(s => s.ExitTime)
      .ToListAsync();
  }
}