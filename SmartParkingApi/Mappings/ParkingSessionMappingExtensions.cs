using SmartParkingApi.DTOs;
using SmartParkingApi.Models;

namespace SmartParkingApi.Mappings;

public static class ParkingSessionMappingExtensions
{
    public static ParkingHistoryResponseDto ToHistoryDto(
        this ParkingSession session)
    {
        return new ParkingHistoryResponseDto
        {
            Id = session.Id,
            LicensePlate = session.LicensePlate,
            VehicleType = session.VehicleType,
            EntryTime = session.EntryTime,
            ExitTime = session.ExitTime!.Value,
            HourlyRate = session.HourlyRate,
            TotalFee = session.TotalFee!.Value
        };
    }
}