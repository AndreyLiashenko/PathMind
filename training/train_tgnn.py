from __future__ import annotations

import csv
import json
import random
from pathlib import Path

import numpy as np
import torch
from torch import nn
from torch.utils.data import DataLoader, TensorDataset

from generate_training_data import OUTPUT_PATH, main as generate_training_data
from tgnn_model import FEATURE_COUNT, TgnnEdgeSpeedModel


REPO_ROOT = Path(__file__).resolve().parent.parent
MODELS_DIR = REPO_ROOT / "models"
MODEL_PATH = MODELS_DIR / "tgnn-edge-speed.onnx"
METADATA_PATH = MODELS_DIR / "tgnn-edge-speed.metadata.json"
SUMMARY_PATH = MODELS_DIR / "tgnn-edge-speed.summary.json"

FEATURE_COLUMNS = [
    "base_speed_kph",
    "current_speed_kph",
    "speed_efficiency",
    "load_factor",
    "traffic_trend",
    "edge_length_km",
]
TARGET_COLUMN = "future_speed_kph"


def load_dataset() -> tuple[np.ndarray, np.ndarray]:
    if not OUTPUT_PATH.exists():
        generate_training_data()

    features: list[list[float]] = []
    targets: list[float] = []
    with OUTPUT_PATH.open("r", encoding="utf-8") as csv_file:
        reader = csv.DictReader(csv_file)
        for row in reader:
            features.append([float(row[column]) for column in FEATURE_COLUMNS])
            targets.append(float(row[TARGET_COLUMN]))

    return np.asarray(features, dtype=np.float32), np.asarray(targets, dtype=np.float32).reshape(-1, 1)


def split_dataset(features: np.ndarray, targets: np.ndarray) -> tuple[np.ndarray, np.ndarray, np.ndarray, np.ndarray]:
    indices = np.arange(len(features))
    np.random.shuffle(indices)

    split_index = int(len(indices) * 0.8)
    train_idx = indices[:split_index]
    val_idx = indices[split_index:]
    return features[train_idx], targets[train_idx], features[val_idx], targets[val_idx]


def train_model(features: np.ndarray, targets: np.ndarray) -> tuple[TgnnEdgeSpeedModel, dict]:
    train_x, train_y, val_x, val_y = split_dataset(features, targets)

    train_ds = TensorDataset(torch.from_numpy(train_x), torch.from_numpy(train_y))
    train_loader = DataLoader(train_ds, batch_size=128, shuffle=True)

    model = TgnnEdgeSpeedModel(input_dim=FEATURE_COUNT, hidden_dim=32)
    optimizer = torch.optim.Adam(model.parameters(), lr=1e-3)
    loss_fn = nn.MSELoss()

    best_val_mae = float("inf")
    best_state = None

    for _ in range(300):
        model.train()
        for batch_x, batch_y in train_loader:
            optimizer.zero_grad()
            predictions = model(batch_x)
            loss = loss_fn(predictions, batch_y)
            loss.backward()
            optimizer.step()

        model.eval()
        with torch.no_grad():
            val_pred = model(torch.from_numpy(val_x))
            val_mae = torch.mean(torch.abs(val_pred - torch.from_numpy(val_y))).item()
        if val_mae < best_val_mae:
            best_val_mae = val_mae
            best_state = {key: value.detach().clone() for key, value in model.state_dict().items()}

    if best_state is None:
        raise RuntimeError("Training did not produce a valid model state.")

    model.load_state_dict(best_state)
    model.eval()

    with torch.no_grad():
        full_pred = model(torch.from_numpy(features))
        mae = torch.mean(torch.abs(full_pred - torch.from_numpy(targets))).item()
        rmse = torch.sqrt(torch.mean(torch.square(full_pred - torch.from_numpy(targets)))).item()

    summary = {
        "samples": int(len(features)),
        "feature_count": FEATURE_COUNT,
        "train_mae": round(float(mae), 6),
        "train_rmse": round(float(rmse), 6),
        "val_mae": round(float(best_val_mae), 6),
    }
    return model, summary


def export_model(model: TgnnEdgeSpeedModel) -> None:
    MODELS_DIR.mkdir(parents=True, exist_ok=True)

    sample = torch.tensor([[55.0, 55.0, 1.0, 0.0, 0.0, 1.0]], dtype=torch.float32)
    torch.onnx.export(
        model,
        sample,
        MODEL_PATH,
        input_names=["features"],
        output_names=["predicted_speed_kph"],
        dynamic_axes={"features": {0: "batch"}, "predicted_speed_kph": {0: "batch"}},
        opset_version=17,
    )

    metadata = {
        "inputName": "features",
        "outputName": "predicted_speed_kph",
        "featureNames": FEATURE_COLUMNS,
    }
    METADATA_PATH.write_text(json.dumps(metadata, indent=2), encoding="utf-8")


def main() -> None:
    random.seed(42)
    np.random.seed(42)
    torch.manual_seed(42)

    features, targets = load_dataset()
    model, summary = train_model(features, targets)
    export_model(model)
    SUMMARY_PATH.write_text(json.dumps(summary, indent=2), encoding="utf-8")

    print(json.dumps({
        "model_path": str(MODEL_PATH),
        "metadata_path": str(METADATA_PATH),
        **summary,
    }, indent=2))


if __name__ == "__main__":
    main()
