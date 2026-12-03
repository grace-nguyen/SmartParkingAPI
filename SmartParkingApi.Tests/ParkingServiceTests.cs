
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SmartParkingApi.Data;
using SmartParkingApi.Models;
using SmartParkingApi.Services;
using SmartParkingApi.Exceptions;
using Xunit;

namespace SmartParkingApi.Tests;

public class ParkingServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly ApplicationDbContext _context;
    private readonly ParkingService _service;

    public ParkingServiceTests()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(_connection)
            .Options;
        
        _context = new ApplicationDbContext(options);
        _context.Database.EnsureCreated();

        _service = new ParkingService(_context);
    }

    public void Dispose()
    {
        _context.Dispose();
        _connection.Dispose();
    }

    [Fact]
    public async Task AddVehicleAsync_ShouldCreateVehicleAndParkingSession()
    {
        // Arrange
        var entryTime = new DateTime(2026, 1, 1, 10, 0, 0);
        var vehicle = new Car("34F-34625", entryTime, 7m);

        // Act 
        await _service.AddVehicleAsync(vehicle);

        // Assert Vehicle
        var savedVehicle = await _context.Vehicles.SingleAsync();

        Assert.Equal(vehicle.LicensePlate, savedVehicle.LicensePlate);
        Assert.Equal(entryTime, savedVehicle.EntryTime);
        Assert.Equal(7m, savedVehicle.HourlyRate);

        // Assert ParkingSession
        var session = await _context.ParkingSessions.SingleAsync();

        Assert.Equal(vehicle.LicensePlate, session.LicensePlate);
        Assert.Equal("Car", session.VehicleType);
        Assert.Equal(entryTime, session.EntryTime);
        Assert.Equal(entryTime, session.EntryTime);
        Assert.Equal(7m, session.HourlyRate);

        Assert.Null(session.ExitTime);
        Assert.Null(session.TotalFee);
        
    }

    [Fact]
    public async Task AddVehicleAsync_DuplicateLicensePlate_ShouldThrowVehicleAlreadyParkedException()
    {
        //Arrange
        var entryTime = new DateTime(2026, 1, 1, 10, 0, 0);

        var firstVehicle = new Car("TEST001", entryTime, 7m);

        var secondVehicle = new Car("TEST001", entryTime.AddMinutes(10), 7m);

        await _service.AddVehicleAsync(firstVehicle);

        _context.ChangeTracker.Clear();

        //Act & Assert
        await Assert.ThrowsAsync<VehicleAlreadyParkedException>(
            () => _service.AddVehicleAsync(secondVehicle)
        );

        _context.ChangeTracker.Clear();

        //Assert database state
        Assert.Equal(1, await _context.Vehicles.CountAsync());
        Assert.Equal(1, await _context.ParkingSessions.CountAsync());
    }
        

    [Fact]
    public async Task CheckoutVehicleAsync_ShouldCompleteParkingSessionAndRemoveVehicle()
    {
        // Arrange
        var licensePlate = "TEST001";
        var entryTime = DateTime.Now.AddMinutes(-10);

        var vehicle = new Car(
            licensePlate,
            entryTime,
            7m
        );

        await _service.AddVehicleAsync(vehicle);

        _context.ChangeTracker.Clear();

        // Act
        var result = await _service.CheckoutVehicleAsync(licensePlate);

        // Assert checkout result
        Assert.NotNull(result);
        Assert.Equal(licensePlate,result.LicensePlate);
        Assert.NotNull(result.ExitTime);
        Assert.NotNull(result.TotalFee);
        Assert.Equal(3.5m, result.TotalFee);

        _context.ChangeTracker.Clear();

        // Assert vehicle is removed
        Assert.Empty(await _context.Vehicles.ToListAsync());

        // Assert parking session is preserved
        var session = await _context.ParkingSessions.SingleAsync();

        Assert.Equal(licensePlate, session.LicensePlate);
        Assert.Equal("Car", session.VehicleType);
        Assert.Equal(entryTime, session.EntryTime);
        Assert.Equal(7m, session.HourlyRate);
        Assert.NotNull(session.ExitTime);
        Assert.Equal(3.5m, session.TotalFee);
        Assert.Equal(result.ExitTime, session.ExitTime);
    }

    [Fact]
    public async Task CheckoutVehicleAsync_NonExistingVehicle_ShouldReturnNull()
    {
        // Arrange
        var vehicle = new Car(
            "TEST001",
            DateTime.Now.AddMinutes(-10),
            7m
        );

        await _service.AddVehicleAsync(vehicle);

        _context.ChangeTracker.Clear();

        // Act
        var result = await _service.CheckoutVehicleAsync("NOT FOUND");

        // Assert checkout result
        Assert.Null(result);

        _context.ChangeTracker.Clear();

        // Assert vehicle remains in database
        var existingVehicle = await _context.Vehicles.SingleAsync();

        Assert.Equal("TEST001", existingVehicle.LicensePlate);

        // Assert parking session remains active
        var session = await _context.ParkingSessions.SingleAsync();

        Assert.Equal("TEST001", session.LicensePlate);
        Assert.Null(session.ExitTime);
        Assert.Null(session.TotalFee);
    }

    [Fact]
    public async Task AddVehicleAsync_AfterCheckout_ShouldCreateNewParkingSession()
    {
        // Arrange
        const string licensePlate = "TEST001";

        var firstEntryTime = DateTime.Now.AddHours(-1);

        var firstVehicle = new Car(
            licensePlate,
            firstEntryTime,
            7m
        );

        await _service.AddVehicleAsync(firstVehicle);
        await _service.CheckoutVehicleAsync(licensePlate);

        _context.ChangeTracker.Clear();

        var secondEntryTime = DateTime.Now;

        var secondVehicle = new Car(
            licensePlate,
            secondEntryTime,
            7m
        );

        //Act
        await _service.AddVehicleAsync(secondVehicle);

        _context.ChangeTracker.Clear();

        // Assert active vehicle
        var activeVehicle = await _context.Vehicles.SingleAsync();

        Assert.Equal(licensePlate, activeVehicle.LicensePlate);
        Assert.Equal(secondEntryTime, activeVehicle.EntryTime);

        // Assert parking session
        var sessions = await _context.ParkingSessions
            .Where(s => s.LicensePlate == licensePlate)
            .OrderBy(s => s.Id)
            .ToListAsync();

        Assert.Equal(2, sessions.Count);

        //First session: completed
        Assert.Equal(firstEntryTime, sessions[0].EntryTime);
        Assert.NotNull(sessions[0].ExitTime);
        Assert.NotNull(sessions[0].TotalFee);

        // Second session: active
        Assert.Equal(secondEntryTime, sessions[1].EntryTime);
        Assert.Null(sessions[1].ExitTime);
        Assert.Null(sessions[1].TotalFee);
    }

    [Fact]
    public async Task GetParkingHistoryAsync_ShouldReturnCompletedSessionsOnly()
    {
        // Arrange
        var entryTime = DateTime.Now.AddHours(-1);

        var vehicle1 = new Car("TEST001", entryTime, 7m);
        var vehicle2 = new Car("TEST002", entryTime, 7m);
        var vehicle3 = new Car("TEST003", entryTime, 7m);

        await _service.AddVehicleAsync(vehicle1);
        await _service.AddVehicleAsync(vehicle2);
        await _service.AddVehicleAsync(vehicle3);

        // Complete two parking session
        await _service.CheckoutVehicleAsync("TEST001");
        await _service.CheckoutVehicleAsync("TEST002");

        _context.ChangeTracker.Clear();

        // Act
        var result = await _service.GetParkingHistoryAsync();

        // Assert
        Assert.Equal(2, result.Count);

        Assert.Contains(result, s => s.LicensePlate == "TEST001");
        Assert.Contains(result, s => s.LicensePlate == "TEST002");

        Assert.DoesNotContain(result, s => s.LicensePlate == "TEST003");
    }

    [Fact]
    public async Task GetParkingHistoryAsync_ShouldReturnSessionsOrderedByExitTimeDescending()
    {
        // Arrange
        var entryTime = new DateTime(2026, 1, 1, 9, 0, 0);

        var session1 = new ParkingSession
        {
            LicensePlate = "TEST001",
            VehicleType = "Car",
            EntryTime = entryTime,
            ExitTime = entryTime.AddHours(1),
            HourlyRate = 7m,
            TotalFee = 7m
        };

        var session2 = new ParkingSession
        {
            LicensePlate = "TEST002",
            VehicleType = "Car",
            EntryTime = entryTime,
            ExitTime = entryTime.AddHours(3),
            HourlyRate = 7m,
            TotalFee = 21m
        };

        var session3 = new ParkingSession
        {
            LicensePlate = "TEST003",
            VehicleType = "Car",
            EntryTime = entryTime,
            ExitTime = entryTime.AddHours(2),
            HourlyRate = 7m,
            TotalFee = 14m
        };

        await _context.ParkingSessions.AddRangeAsync(
            session1,
            session2,
            session3
        );

        await _context.SaveChangesAsync();

        _context.ChangeTracker.Clear();

        // Act
        var result = await _service.GetParkingHistoryAsync();

        // Assert
        Assert.Equal(
            new[] { "TEST002","TEST003","TEST001" },
            result.Select(s => s.LicensePlate).ToArray()
        );
    }

}

