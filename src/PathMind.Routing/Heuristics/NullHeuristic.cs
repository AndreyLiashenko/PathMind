using PathMind.Core.Interfaces;
using PathMind.Core.Models;

namespace PathMind.Routing.Heuristics;

public sealed class NullHeuristic : IHeuristic
{
    public double Estimate(Node current, Node target, double arrivalTimeSeconds = 0d) => 0d;
}
