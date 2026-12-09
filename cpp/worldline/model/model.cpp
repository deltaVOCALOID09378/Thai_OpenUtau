// ============================================================================
// Date         : 02/12/2026 (B.E. 2569 / A.D. 2026)
// File Name    : model.cpp
// Version      : 1.2
// Author Credit: Made And Checked By DELTA SYNTH & Gemini AI [ Original by OpenUtau / Worldline Contributors ]
// File Location: cpp/worldline/model/model.cpp
// Description  : Consolidated WORLD/Platinum acoustic model container with safe range trimming and clamped remapping.
// ============================================================================

#include "model.h"

#include <algorithm>
#include <cmath>
#include <memory>

#include "world/cheaptrick.h"
#include "world/constantnumbers.h"
#include "world/d4c.h"
#include "world/dio.h"
#include "world/synthesis.h"
#include "worldline/common/vec_utils.h"
#include "worldline/platinum/platinum.h"
#include "worldline/platinum/synthesisplatinum.h"

namespace worldline {

namespace {

template <typename T>
void TrimVectorRange(std::vector<T>& vec, int start, int length) {
  if (vec.empty()) {
    return;
  }
  size_t s = static_cast<size_t>(std::max(0, start));
  if (s >= vec.size()) {
    vec.clear();
    return;
  }
  if (s > 0) {
    vec.erase(vec.begin(), vec.begin() + static_cast<std::ptrdiff_t>(s));
  }
  size_t len = static_cast<size_t>(std::max(0, length));
  if (len < vec.size()) {
    vec.erase(vec.begin() + static_cast<std::ptrdiff_t>(len), vec.end());
  }
}

}  // namespace

Model::Model(std::vector<double> samples, int fs, double frame_ms,
             std::unique_ptr<F0Estimator> f0_estimator)
    : samples_(std::move(samples)),
      fs_(fs),
      frame_ms_(frame_ms),
      f0_estimator_(std::move(f0_estimator)) {}
Model::Model(int fs, double frame_ms, int fft_size)
    : fs_(fs), frame_ms_(frame_ms), fft_size_(fft_size) {}

void Model::BuildF0() {
  if (!f0_estimator_ || samples_.empty() || fs_ <= 0 || frame_ms_ <= 0.0) {
    return;
  }
  f0_estimator_->Estimate(samples_, fs_, frame_ms_, &f0_, &ts_);
}

void Model::BuildSp() {
  if (samples_.empty() || f0_.empty() || ts_.empty() || fs_ <= 0) {
    return;
  }
  CheapTrickOption ct_option;
  InitializeCheapTrickOption(fs_, &ct_option);
  fft_size_ = ct_option.fft_size;
  sp_ = vec2d(fft_size_ / 2 + 1, f0_.size(), 0);
  std::vector<double*> sp_wrapper = vec2d_wrapper(sp_);
  CheapTrick(samples_.data(), static_cast<int>(samples_.size()), fs_,
             ts_.data(), f0_.data(), static_cast<int>(f0_.size()), &ct_option,
             sp_wrapper.data());
}

void Model::BuildAp() {
  if (samples_.empty() || f0_.empty() || ts_.empty() || fs_ <= 0 ||
      fft_size_ <= 0) {
    return;
  }
  D4COption d4c_option;
  InitializeD4COption(&d4c_option);
  d4c_option.threshold = 0;
  ap_ = vec2d(fft_size_ / 2 + 1, f0_.size(), 0);
  std::vector<double*> ap_wrapper = vec2d_wrapper(ap_);
  D4C(samples_.data(), static_cast<int>(samples_.size()), fs_, ts_.data(),
      f0_.data(), static_cast<int>(f0_.size()), fft_size_, &d4c_option,
      ap_wrapper.data());
}

void Model::BuildResidual() {
  if (samples_.empty() || f0_.empty() || ts_.empty() || sp_.empty() ||
      fs_ <= 0 || fft_size_ <= 0) {
    return;
  }
  std::vector<double*> sp_wrapper = vec2d_wrapper(sp_);
  residual_ = vec2d(fft_size_, f0_.size(), 0);
  std::vector<double*> residual_wrapper = vec2d_wrapper(residual_);
  Platinum(samples_.data(), static_cast<int>(samples_.size()), fs_, ts_.data(),
           f0_.data(), static_cast<int>(f0_.size()), sp_wrapper.data(),
           fft_size_, residual_wrapper.data());
}

void Model::SynthParams(std::vector<std::vector<double>>* tension,
                        std::vector<double>* breathiness,
                        std::vector<double>* voicing) {
  if (sp_.empty() || f0_.empty()) {
    tension->clear();
    breathiness->clear();
    voicing->clear();
    return;
  }
  *tension = vec2d(sp_[0].size(), f0_.size(), 1);
  *breathiness = std::vector<double>(f0_.size(), 1);
  *voicing = std::vector<double>(f0_.size(), 1);
}

void Model::Synth(std::vector<std::vector<double>>& tension,
                  std::vector<double>& breathiness,
                  std::vector<double>& voicing) {
  if (f0_.empty() || sp_.empty() || ap_.empty() || frame_ms_ <= 0.0 ||
      fs_ <= 0) {
    samples_.clear();
    return;
  }
  int y_len =
      static_cast<int>(fs_ * (f0_.size() - 1) * frame_ms_ / 1000.0) + 1;
  std::vector<double> y(y_len);
  std::vector<double*> sp_wrapper = vec2d_wrapper(sp_);
  std::vector<double*> ap_wrapper = vec2d_wrapper(ap_);
  std::vector<double*> tension_wrapper = vec2d_wrapper(tension);
  Synthesis(f0_.data(), static_cast<int>(f0_.size()), sp_wrapper.data(),
            ap_wrapper.data(), fft_size_, frame_ms_, fs_,
            tension_wrapper.data(), breathiness.data(), voicing.data(), y_len,
            y.data());
  samples_ = std::move(y);
}

void Model::SynthPlatinum() {
  if (f0_.empty() || sp_.empty() || residual_.empty() || frame_ms_ <= 0.0 ||
      fs_ <= 0) {
    samples_.clear();
    return;
  }
  int y_len =
      static_cast<int>(fs_ * (f0_.size() - 1) * frame_ms_ / 1000.0) + 1;
  std::vector<double> y(y_len);
  std::vector<double*> sp_wrapper = vec2d_wrapper(sp_);
  std::vector<double*> residual_wrapper = vec2d_wrapper(residual_);
  SynthesisPlatinum(f0_.data(), static_cast<int>(f0_.size()), sp_wrapper.data(),
                    residual_wrapper.data(), fft_size_, frame_ms_, fs_, y_len,
                    y.data());

  samples_ = std::move(y);
}

void Model::Trim(int start, int length) {
  int safe_start = std::max(0, start);
  int safe_length = std::max(0, length);
  int start_samples = static_cast<int>(frame_ms_ * safe_start * fs_ / 1000.0);
  int length_samples = static_cast<int>(frame_ms_ * safe_length * fs_ / 1000.0);

  TrimVectorRange(samples_, start_samples, length_samples);
  TrimVectorRange(f0_, safe_start, safe_length);
  TrimVectorRange(ts_, safe_start, safe_length);
  if (!ts_.empty()) {
    const double t0 = ts_[0];
    for (double& t : ts_) {
      t -= t0;
    }
  }
  TrimVectorRange(sp_, safe_start, safe_length);
  TrimVectorRange(ap_, safe_start, safe_length);
  TrimVectorRange(residual_, safe_start, safe_length);
}

void Model::Remap(const std::vector<double>& mapping) {
  const auto& other = !ap_.empty() ? ap_ : residual_;
  if (f0_.empty() || sp_.empty() || other.empty() || frame_ms_ <= 0.0) {
    return;
  }
  const int max_idx = static_cast<int>(f0_.size()) - 1;
  std::vector<double> new_f0;
  std::vector<std::vector<double>> new_sp;
  std::vector<std::vector<double>> new_other;
  new_f0.reserve(mapping.size());
  new_sp.reserve(mapping.size());
  new_other.reserve(mapping.size());
  for (double p : mapping) {
    double pos = p / frame_ms_;
    int idx = static_cast<int>(std::floor(pos));
    if (idx < 0) {
      idx = 0;
      pos = 0.0;
    }
    double t = std::clamp(pos - idx, 0.0, 1.0);
    int i0 = std::min(idx, max_idx);
    int i1 = std::min(idx + 1, max_idx);
    new_f0.push_back(f0_[i0] * (1.0 - t) + f0_[i1] * t);
    new_sp.push_back(vec_lerp(sp_[i0], sp_[i1], t));
    new_other.push_back(vec_lerp(other[i0], other[i1], t));
  }
  f0_ = std::move(new_f0);
  sp_ = std::move(new_sp);
  if (!ap_.empty()) {
    ap_ = std::move(new_other);
  } else {
    residual_ = std::move(new_other);
  }
}

double Model::GetVoicedRatio() {
  if (f0_.empty()) {
    return 0.0;
  }
  int voiced = static_cast<int>(std::count_if(
      f0_.begin(), f0_.end(),
      [](double f) { return f > world::kFloorF0StoneMask; }));
  return static_cast<double>(voiced) / static_cast<double>(f0_.size());
}

int Model::MsToSamples(double ms) { return static_cast<int>(ms * fs_ / 1000); }

}  // namespace worldline
