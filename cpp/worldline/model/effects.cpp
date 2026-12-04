// ============================================================================
// Date         : 02/12/2026 (B.E. 2569 / A.D. 2026)
// File Name    : effects.cpp
// Version      : 1.2
// Author Credit: Made And Checked By DELTA SYNTH & Gemini AI [ Original by OpenUtau / Worldline Contributors ]
// File Location: cpp/worldline/model/effects.cpp
// Description  : Consolidated spectral gender/tension/auto-gain effects with reusable frame buffer and clamped index bounds.
// ============================================================================

#include "effects.h"

#include <algorithm>
#include <cmath>
#include <iostream>
#include <numeric>
#include <vector>

#include "spline.h"

namespace worldline {

static void GenderWeights(std::vector<int>& indexes,
                          std::vector<double>& weights, int width,
                          double ratio) {
  for (int i = 0; i < width; ++i) {
    double p = i * ratio;
    int i1 = std::clamp(static_cast<int>(std::floor(p)), 0, width - 1);
    int i2 = std::clamp(static_cast<int>(std::ceil(p)), 0, width - 1);
    if (i1 == i2) {
      if (i1 == 0) {
        indexes[i] = i1 + 1;
        weights[i] = 1;
      } else {
        indexes[i] = i1;
        weights[i] = 0;
      }
    } else {
      indexes[i] = i1;
      weights[i] = p - std::floor(p);
    }
  }
}

void ShiftGender(std::vector<std::vector<double>>& sp, int value) {
  if (sp.empty() || sp[0].empty()) {
    return;
  }
  double ratio = std::pow(2, value * 0.01);
  if (ratio == 1 || ratio <= 0) {
    return;
  }
  int width = static_cast<int>(sp[0].size());
  if (width <= 1) {
    return;
  }
  std::vector<int> indexes(width);
  std::vector<double> weights(width);
  GenderWeights(indexes, weights, width, ratio);
  std::vector<double> buffer(width);
  for (auto& frame : sp) {
    if (static_cast<int>(frame.size()) < width) {
      continue;
    }
    std::copy(frame.begin(), frame.begin() + width, buffer.begin());
    for (int i = 0; i < width; ++i) {
      int i1 = std::clamp(indexes[i] - 1, 0, width - 2);
      double t = weights[i];
      frame[i] = buffer[i1] * (1.0 - t) + buffer[i1 + 1] * t;
    }
  }
}

void ShiftGender(double* sp, int width, int value) {
  if (sp == nullptr || width <= 1) {
    return;
  }
  double ratio = std::pow(2, value * 0.01);
  if (ratio == 1 || ratio <= 0) {
    return;
  }
  std::vector<int> indexes(width);
  std::vector<double> weights(width);
  GenderWeights(indexes, weights, width, ratio);
  std::vector<double> temp(width);
  std::copy(sp, sp + width, temp.begin());
  for (int i = 0; i < width; ++i) {
    int i1 = std::clamp(indexes[i] - 1, 0, width - 2);
    double t = weights[i];
    sp[i] = temp[i1] * (1.0 - t) + temp[i1 + 1] * t;
  }
}

static void Logspace(std::vector<double>& vec, int i0, int i1, double power,
                     double v0, double v1) {
  int safe_i0 = std::max(0, i0);
  int safe_i1 = std::min(i1, static_cast<int>(vec.size()));
  if (safe_i1 <= safe_i0) {
    return;
  }
  double delta = (v1 - v0) / (safe_i1 - safe_i0);
  double v = v0;
  for (int i = safe_i0; i < safe_i1; ++i) {
    vec[i] = std::pow(power, v);
    v += delta;
  }
}

std::vector<double> GetTensionCoefficients1(double f0, int fs, int value,
                                            int width) {
  (void)f0;
  (void)fs;
  if (width <= 0) {
    return {};
  }
  std::vector<double> envelope(width);
  int p1 = static_cast<int>(75.0 / 1024 * width);
  int p2 = static_cast<int>(450.0 / 1024 * width);
  int p3 = static_cast<int>(525.0 / 1024 * width);
  int p4 = static_cast<int>(585.0 / 1024 * width);
  double factor = value * 0.01;
  Logspace(envelope, 0, p1, 8, 0 * factor, 1 * factor);
  Logspace(envelope, p1, p2, 8, 1 * factor, 2 * factor);
  Logspace(envelope, p2, p3, 8, 2 * factor, 0 * factor);
  Logspace(envelope, p3, p4, 8, 0 * factor, -0.75 * factor);
  Logspace(envelope, p4, width, 8, -0.75 * factor, -0.75 * factor);
  return envelope;
}

std::vector<double> GetTensionCoefficients(double f0, int fs, int value,
                                           int width) {
  if (width <= 0) {
    return {};
  }
  std::vector<double> envelope(width, 1);
  if (f0 < 50 || fs <= 0) {
    return envelope;
  }
  double v = value * 0.01;
  double s0 = -1.5 * v;
  double s1 = v < 0 ? 4 * v : 2 * v;
  std::vector<double> px;
  std::vector<double> py;
  double f0_bins = f0 / (fs / 2.0) * width;
  if (f0_bins <= 0.0) {
    return envelope;
  }
  int x = 0;
  px.push_back(x * f0_bins);
  py.push_back(s0);
  x++;
  px.push_back(x * f0_bins);
  py.push_back(s0);
  x += 3;
  while (x * f0_bins < 250) {
    px.push_back(x * f0_bins);
    py.push_back(s1);
    x++;
  }
  while (x * f0_bins < 350) {
    x++;
  }
  while (x * f0_bins < width + f0_bins) {
    px.push_back(x * f0_bins);
    py.push_back(0);
    x++;
  }
  if (px.size() < 3) {
    return envelope;
  }
  tk::spline spline(px, py);
  for (int i = 0; i < width; ++i) {
    envelope[i] = std::exp(spline(i));
  }
  return envelope;
}

void AutoGain(std::vector<double>& samples, double src_max, double out_max,
              double voiced_ratio, int volume, int peakComp) {
  // Weighs between max of full audio file and max of synthed section
  // based on voiced ratio of synthed section to avoid overamplifying consonants.
  double weight = 1.0 / (1.0 + std::exp(5.0 - 10.0 * voiced_ratio));
  double max = out_max * weight + src_max * (1.0 - weight);
  double gain = volume * 0.01;
  double auto_gain = max == 0 ? 1.0 : std::pow(0.5 / max, peakComp * 0.01);
  const double scale = auto_gain * gain;
  if (scale != 1.0) {
    for (double& s : samples) {
      s *= scale;
    }
  }
}

}  // namespace worldline
