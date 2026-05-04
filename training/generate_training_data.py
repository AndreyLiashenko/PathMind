from __future__ import annotations

import csv
import itertools
import json
from pathlib import Path


REPO_ROOT = Path(__file__).resolve().parent.parent
GRAPHS_DIR = REPO_ROOT / "data" / "graphs"
ARTIFACTS_DIR = Path(__file__).resolve().parent / "artifacts"
OUTPUT_PATH = ARTIFACTS_DIR / "edge_speed_training.csv"


def calculate_current_speed(base_speed: float, speed_efficiency: float, load_factor: float, traffic_trend: float) -> float:
    raw = (base_speed * max(speed_efficiency, 0.15)) - (base_speed * load_factor * 0.35) + (traffic_trend * 4.0)
    return max(raw, 5.0)


def calculate_future_speed(base_speed: float, current_speed: float, load_factor: float, traffic_trend: float, edge_length_km: float) -> float:
    predicted = (
        (0.55 * current_speed)
        + (0.35 * base_speed)
        - (12.0 * load_factor)
        + (6.0 * traffic_trend)
        - (0.5 * edge_length_km)
    )
    return max(predicted, 5.0)


def iter_graph_edges():
    for graph_path in sorted(GRAPHS_DIR.glob("*.json")):
        graph = json.loads(graph_path.read_text(encoding="utf-8"))
        for edge in graph["edges"]:
            yield graph["name"], edge


def generate_rows():
    speed_efficiency_values = [0.2, 0.35, 0.5, 0.7, 0.85, 1.0]
    load_factor_values = [0.0, 0.25, 0.5, 0.75, 0.9]
    traffic_trend_values = [-0.5, -0.25, 0.0, 0.25, 0.5]

    for graph_name, edge in iter_graph_edges():
        base_speed = float(edge["speedKph"])
        edge_length_km = float(edge["lengthMeters"]) / 1000.0

        for speed_efficiency, load_factor, traffic_trend in itertools.product(
            speed_efficiency_values,
            load_factor_values,
            traffic_trend_values,
        ):
            current_speed = calculate_current_speed(base_speed, speed_efficiency, load_factor, traffic_trend)
            future_speed = calculate_future_speed(base_speed, current_speed, load_factor, traffic_trend, edge_length_km)

            yield {
                "graph_name": graph_name,
                "edge_id": edge["id"],
                "base_speed_kph": round(base_speed, 4),
                "current_speed_kph": round(current_speed, 4),
                "speed_efficiency": round(speed_efficiency, 4),
                "load_factor": round(load_factor, 4),
                "traffic_trend": round(traffic_trend, 4),
                "edge_length_km": round(edge_length_km, 4),
                "future_speed_kph": round(future_speed, 4),
            }


def main() -> None:
    ARTIFACTS_DIR.mkdir(parents=True, exist_ok=True)
    rows = list(generate_rows())
    if not rows:
        raise RuntimeError("No graph edges were found to generate ML training data.")

    fieldnames = list(rows[0].keys())
    with OUTPUT_PATH.open("w", newline="", encoding="utf-8") as csv_file:
        writer = csv.DictWriter(csv_file, fieldnames=fieldnames)
        writer.writeheader()
        writer.writerows(rows)

    print(f"Generated {len(rows)} rows -> {OUTPUT_PATH}")


if __name__ == "__main__":
    main()
