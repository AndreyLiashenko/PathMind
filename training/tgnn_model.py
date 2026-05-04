from __future__ import annotations

import torch
from torch import nn


FEATURE_COUNT = 6


class TgnnEdgeSpeedModel(nn.Module):
    """
    Bootstrap ONNX-friendly edge-speed regressor.

    This is the first ML slice for PathMind: a compact feed-forward model that
    predicts next-step edge speed from the current traffic state. It keeps the
    export/inference contract stable while the full diffusion-GRU TGNN port is
    still pending.
    """

    def __init__(self, input_dim: int = FEATURE_COUNT, hidden_dim: int = 32):
        super().__init__()
        self.network = nn.Sequential(
            nn.Linear(input_dim, hidden_dim),
            nn.ReLU(),
            nn.Linear(hidden_dim, hidden_dim // 2),
            nn.ReLU(),
            nn.Linear(hidden_dim // 2, 1),
        )

    def forward(self, features: torch.Tensor) -> torch.Tensor:
        return self.network(features)
