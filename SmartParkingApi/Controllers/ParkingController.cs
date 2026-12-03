using System.Linq;
using Microsoft.AspNetCore.Mvc;
using SmartParkingApi.Interfaces;
using SmartParkingApi.Models;
using SmartParkingApi.Services;
using SmartParkingApi.DTOs;
using Microsoft.AspNetCore.Authorization;
using SmartParkingApi.Constants;
using SmartParkingApi.Mappings;

namespace SmartParkingApi.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public class ParkingController : ControllerBase
{
  private readonly IParkingService _parkingService;
  // Inject the parking service through the constructor
  public ParkingController(IParkingService parkingService)
  {
    _parkingService = parkingService;
  }

  [HttpGet()]
  [Authorize(Roles = UserRoles.Admin + "," + UserRoles.Staff)]
  public async Task<ActionResult<List<Vehicle>>> GetParkingVehicles()
  {
    // Get the list of vehicles
    var list = await _parkingService.GetVehiclesAsync();

    // Sort the list by parking fee in descending order
    var vehicles = list.OrderByDescending(v => v.CalculateParkingFee()).ToList();

    var dtos = vehicles.Select(v => v.ToDto());

    return Ok(dtos); // Return the sorted list
  }

  [HttpGet("{licensePlate}")]
  [Authorize(Roles = UserRoles.Admin)]
  public async Task<ActionResult<Vehicle>> GetByPlate(string licensePlate)
  {
    // Get the vehicle by license plate
    var list = await _parkingService.GetVehiclesAsync();
    var vehicle = list.FirstOrDefault(v => v.LicensePlate == licensePlate);

    if (vehicle == null)
    {
      return NotFound(new { message = "Vehicle not found" });
    }

    return Ok(vehicle.ToDto());
  }


  [HttpPost]
  [Authorize(Roles = UserRoles.Admin + "," + UserRoles.Staff)]
  [ProducesResponseType(typeof(ErrorResponse), StatusCodes.Status409Conflict)]
  public async Task<IActionResult> AddVehicle([FromBody] VehicleDto vehicleDto)
  {
    Vehicle? newVehicle = vehicleDto.VehicleType switch
    {
      VehicleType.Car => new Car(
        vehicleDto.LicensePlate, 
        DateTime.Now, 
        ParkingRates.CarHourly
      ),

      VehicleType.Van => new Van(
        vehicleDto.LicensePlate, 
        DateTime.Now, 
        ParkingRates.VanHourly
      ),

      VehicleType.Motorbike => new Motorbike(
        vehicleDto.LicensePlate, 
        DateTime.Now, 
        ParkingRates.MotorbikeHourly
      ),

      _ => null
    };

    if (newVehicle == null)
    {
      return BadRequest(new { message = "Invalid vehicle type. Support: car, van, motorbike" });
    }

    // Add the new vehicle to the parking service
    await _parkingService.AddVehicleAsync(newVehicle);

    return CreatedAtAction(
      nameof(GetByPlate), 
      new { licensePlate = newVehicle.LicensePlate }, 
      new {
        message = "Vehicle added successfully",
        data = newVehicle
      }
    );
  }

  [HttpDelete("{licensePlate}")]
  [Authorize(Roles = UserRoles.Admin)]

  public async Task<IActionResult> CheckoutVehicle(string licensePlate)
  {
    var session = await _parkingService
      .CheckoutVehicleAsync(licensePlate);

    if (session == null)
    {
      return NotFound(new
      {
        message = $"Vehicle with license plate {licensePlate} not found"
      });
    }

    var duration = session.ExitTime!.Value - session.EntryTime;

    return Ok(new
    {
      message = "Vehicle checked out successfully",
      data = new
      {
        licensePlate = session.LicensePlate,
        entryTime = session.EntryTime,
        exitTime = session.ExitTime,
        duration = $"{Math.Floor(duration.TotalHours)}h {duration.Minutes}m",
        totalFee = session.TotalFee,
        currency = "AUD"
      }
    });
  }

  [HttpGet("history")]
  [Authorize(Roles = UserRoles.Admin)]
  public async Task<IActionResult> GetParkingHistory()
  {
    var sessions = await _parkingService.GetParkingHistoryAsync();

    var result = sessions
      .Select(s => s.ToHistoryDto())
      .ToList();
    return Ok(result);
  }
}




