using PathMind.Core.Models;

namespace PathMind.Core.Interfaces;

public interface IHeuristic
{
    double Estimate(Node current, Node target, double arrivalTimeSeconds = 0d);
}
