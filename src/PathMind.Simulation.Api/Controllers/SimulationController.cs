using Microsoft.AspNetCore.Mvc;
using PathMind.Core.Interfaces;
using PathMind.Core.Models;
using PathMind.Simulation.Api.DTOs;

namespace PathMind.Simulation.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public sealed class SimulationController : ControllerBase
{
    private readonly ITrafficSimulationService _simulationService;

    public SimulationController(ITrafficSimulationService simulationService)
    {
        _simulationService = simulationService;
    }

    [HttpPost("start")]
    public ActionResult<SimulationStatusDto> Start([FromBody] SimulationStartRequestDto request)
    {
        try
        {
            var snapshot = _simulationService.Start(new SimulationStartOptions(
                request.VehicleCount,
                request.TickIntervalMs,
                request.SpeedMultiplier,
                request.RandomSeed));

            return Ok(ToDto(snapshot));
        }
        catch (InvalidOperationException exception)
        {
            return Conflict(new ProblemDetails
            {
                Title = "Simulation cannot be started.",
                Detail = exception.Message
            });
        }
    }

    [HttpPost("stop")]
    public ActionResult<SimulationStatusDto> Stop()
    {
        var snapshot = _simulationService.Stop();
        return Ok(ToDto(snapshot));
    }

    [HttpGet("status")]
    public ActionResult<SimulationStatusDto> GetStatus()
    {
        return Ok(ToDto(_simulationService.GetStatus()));
    }

    private static SimulationStatusDto ToDto(SimulationSnapshot snapshot) =>
        new(
            snapshot.IsRunning,
            snapshot.GraphName,
            snapshot.VehicleCount,
            snapshot.CompletedVehicleCount,
            snapshot.TickCount,
            snapshot.ElapsedSimulationSeconds,
            snapshot.TickIntervalMs,
            snapshot.SpeedMultiplier,
            snapshot.Vehicles
                .Select(vehicle => new SimulationVehicleDto(
                    vehicle.VehicleId,
                    vehicle.SourceId,
                    vehicle.TargetId,
                    vehicle.CurrentNodeId,
                    vehicle.CurrentEdgeId,
                    vehicle.EdgeProgressPercent,
                    vehicle.Latitude,
                    vehicle.Longitude,
                    vehicle.IsCompleted))
                .ToArray());
}
