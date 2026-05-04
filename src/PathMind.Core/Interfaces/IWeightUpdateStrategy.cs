namespace PathMind.Core.Interfaces;

public interface IWeightUpdateStrategy
{
    double UpdateSpeed(double currentSpeedKph, double observedSpeedKph);
}
