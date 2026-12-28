using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using K4os.Hash.xxHash;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using OpenUtau.Core.Render;
using OpenUtau.Core.Util;
using Serilog;

namespace OpenUtau.Core.DiffSinger {

    public class DiffSingerCache {
        private const string FormatHeader = "TENSORCACHE";

        private readonly ulong hash;
        private readonly string filename;

        public ulong Hash => hash;
        public string Filename => filename;

        public DiffSingerCache(ulong identifier, ICollection<NamedOnnxValue> inputs) {
            using var stream = new MemoryStream(4096);
            using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true)) {
                writer.Write(identifier);
                foreach (var onnxValue in inputs.OrderBy(v => v.Name, StringComparer.InvariantCulture)) {
                    SerializeNamedOnnxValue(writer, onnxValue);
                }
                writer.Flush();
            }

            if (stream.TryGetBuffer(out ArraySegment<byte> buffer) && buffer.Array != null) {
                hash = XXH64.DigestOf(buffer.Array, buffer.Offset, buffer.Count);
            } else {
                hash = XXH64.DigestOf(stream.ToArray());
            }
            filename = $"ds-{hash:x16}.tensorcache";
        }

        public ICollection<NamedOnnxValue>? Load() {
            var cachePath = Path.Join(PathManager.Inst.CachePath, filename);
            lock (Renderers.GetCacheLock(cachePath)) {
                if (!FileSystemSafety.IsReadableLocalFile(cachePath)) return null;

                var result = new List<NamedOnnxValue>();
                try {
                    using var stream = new FileStream(cachePath, FileMode.Open, FileAccess.Read, FileShare.Read, bufferSize: 65536, FileOptions.SequentialScan);
                    using var reader = new BinaryReader(stream);
                    if (reader.ReadString() != FormatHeader) {
                        throw new InvalidDataException($"[TensorCache] Unexpected file header in {filename}.");
                    }
                    var count = reader.ReadInt32();
                    if (count < 0 || count > 64) {
                        throw new InvalidDataException($"[TensorCache] Invalid tensor count {count} in {filename}.");
                    }
                    for (var i = 0; i < count; ++i) {
                        result.Add(DeserializeNamedOnnxValue(reader));
                    }
                    return result;
                } catch (Exception e) {
                    Log.Warning(e,
                        "[TensorCache] Corrupt or unreadable cache file {Filename}, regenerating. Root cause: {Msg}", filename, e.Message);
                    TryDeleteUnlocked(cachePath);
                    return null;
                }
            }
        }

        public void Delete() {
            var cachePath = Path.Join(PathManager.Inst.CachePath, filename);
            lock (Renderers.GetCacheLock(cachePath)) {
                TryDeleteUnlocked(cachePath);
            }
        }

        static void TryDeleteUnlocked(string cachePath) {
            try {
                if (File.Exists(cachePath)) {
                    File.Delete(cachePath);
                }
            } catch {
                // Ignore transient file-in-use cleanup failures.
            }
        }

        public void Save(ICollection<NamedOnnxValue> outputs) {
            var cachePath = Path.Join(PathManager.Inst.CachePath, filename);
            lock (Renderers.GetCacheLock(cachePath)) {
                string tempPath = $"{cachePath}.{Guid.NewGuid():N}.tmp";
                try {
                    string? dir = Path.GetDirectoryName(cachePath);
                    if (!string.IsNullOrEmpty(dir)) {
                        Directory.CreateDirectory(dir);
                    }
                    using (var stream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, bufferSize: 65536))
                    using (var writer = new BinaryWriter(stream)) {
                        writer.Write(FormatHeader);
                        writer.Write(outputs.Count);
                        foreach (var onnxValue in outputs) {
                            SerializeNamedOnnxValue(writer, onnxValue);
                        }
                    }
                    File.Move(tempPath, cachePath, overwrite: true);
                } catch (Exception e) {
                    Log.Warning(e, "[TensorCache] Failed to write cache file {Filename}.", filename);
                    TryDeleteUnlocked(tempPath);
                }
            }
        }

        private static void SerializeNamedOnnxValue(BinaryWriter writer, NamedOnnxValue namedOnnxValue) {
            if (namedOnnxValue.ValueType != OnnxValueType.ONNX_TYPE_TENSOR) {
                throw new NotSupportedException(
                    $"[TensorCache] The only supported ONNX value type is {OnnxValueType.ONNX_TYPE_TENSOR}. Got {namedOnnxValue.ValueType} instead."
                    );
            }
            // name
            writer.Write(namedOnnxValue.Name);
            var tensorBase = (TensorBase) namedOnnxValue.Value;
            var elementType = tensorBase.GetTypeInfo().ElementType;
            // dtype
            writer.Write((int)elementType);
            switch (elementType) {
                case TensorElementType.Float: {
                    var tensor = namedOnnxValue.AsTensor<float>();
                    SerializeTensor(writer, tensor);
                    break;
                }
                case TensorElementType.UInt8: {
                    var tensor = namedOnnxValue.AsTensor<byte>();
                    SerializeTensor(writer, tensor);
                    break;
                }
                case TensorElementType.Int8: {
                    var tensor = namedOnnxValue.AsTensor<sbyte>();
                    SerializeTensor(writer, tensor);
                    break;
                }
                case TensorElementType.UInt16: {
                    var tensor = namedOnnxValue.AsTensor<ushort>();
                    SerializeTensor(writer, tensor);
                    break;
                }
                case TensorElementType.Int16: {
                    var tensor = namedOnnxValue.AsTensor<short>();
                    SerializeTensor(writer, tensor);
                    break;
                }
                case TensorElementType.Int32: {
                    var tensor = namedOnnxValue.AsTensor<int>();
                    SerializeTensor(writer, tensor);
                    break;
                }
                case TensorElementType.Int64: {
                    var tensor = namedOnnxValue.AsTensor<long>();
                    SerializeTensor(writer, tensor);
                    break;
                }
                case TensorElementType.String: {
                    var tensor = namedOnnxValue.AsTensor<string>();
                    SerializeTensor(writer, tensor);
                    break;
                }
                case TensorElementType.Bool: {
                    var tensor = namedOnnxValue.AsTensor<bool>();
                    SerializeTensor(writer, tensor);
                    break;
                }
                case TensorElementType.Float16: {
                    var tensor = namedOnnxValue.AsTensor<Float16>();
                    SerializeTensor(writer, tensor);
                    break;
                }
                case TensorElementType.Double: {
                    var tensor = namedOnnxValue.AsTensor<double>();
                    SerializeTensor(writer, tensor);
                    break;
                }
                case TensorElementType.UInt32: {
                    var tensor = namedOnnxValue.AsTensor<uint>();
                    SerializeTensor(writer, tensor);
                    break;
                }
                case TensorElementType.UInt64: {
                    var tensor = namedOnnxValue.AsTensor<ulong>();
                    SerializeTensor(writer, tensor);
                    break;
                }
                case TensorElementType.BFloat16: {
                    var tensor = namedOnnxValue.AsTensor<BFloat16>();
                    SerializeTensor(writer, tensor);
                    break;
                }
                case TensorElementType.Complex64:
                case TensorElementType.Complex128:
                case TensorElementType.DataTypeMax:
                default:
                    throw new NotSupportedException($"[TensorCache] Unsupported tensor element type: {elementType}.");
            }
        }

        private static void SerializeTensor<T>(BinaryWriter writer, Tensor<T> tensor) {
            if (tensor.IsReversedStride) {
                throw new NotSupportedException("[TensorCache] Tensors in reversed strides are not supported.");
            }
            // rank
            writer.Write(tensor.Rank);
            // shape
            foreach (var dim in tensor.Dimensions) {
                writer.Write(dim);
            }
            // size
            var size = (int)tensor.Length;
            writer.Write(size);
            if (typeof(T) == typeof(string)) {
                // string tensor
                // data
                foreach (var element in tensor.ToArray()) {
                    writer.Write(element?.ToString() ?? string.Empty);
                }
            } else if (size > 0) {
                // Zero-copy fast path for common DenseTensor numeric types (avoids tensor.ToArray() + byte[] double allocation).
                if (tensor is DenseTensor<float> df) {
                    writer.Write(MemoryMarshal.AsBytes(df.Buffer.Span));
                } else if (tensor is DenseTensor<long> dl) {
                    writer.Write(MemoryMarshal.AsBytes(dl.Buffer.Span));
                } else if (tensor is DenseTensor<int> di) {
                    writer.Write(MemoryMarshal.AsBytes(di.Buffer.Span));
                } else if (tensor is DenseTensor<double> dd) {
                    writer.Write(MemoryMarshal.AsBytes(dd.Buffer.Span));
                } else if (tensor is DenseTensor<bool> db) {
                    writer.Write(MemoryMarshal.AsBytes(db.Buffer.Span));
                } else if (tensor is DenseTensor<byte> du8) {
                    writer.Write(du8.Buffer.Span);
                } else if (tensor is DenseTensor<sbyte> di8) {
                    writer.Write(MemoryMarshal.AsBytes(di8.Buffer.Span));
                } else if (tensor is DenseTensor<short> di16) {
                    writer.Write(MemoryMarshal.AsBytes(di16.Buffer.Span));
                } else if (tensor is DenseTensor<ushort> du16) {
                    writer.Write(MemoryMarshal.AsBytes(du16.Buffer.Span));
                } else if (tensor is DenseTensor<uint> du32) {
                    writer.Write(MemoryMarshal.AsBytes(du32.Buffer.Span));
                } else if (tensor is DenseTensor<ulong> du64) {
                    writer.Write(MemoryMarshal.AsBytes(du64.Buffer.Span));
                } else {
                    // Fallback for exotic element types (e.g., Float16, BFloat16) or non-dense tensors.
                    var data = new byte[size * tensor.GetTypeInfo().TypeSize];
                    Buffer.BlockCopy(tensor.ToArray(), 0, data, 0, data.Length);
                    writer.Write(data);
                }
            }
        }

        private static NamedOnnxValue DeserializeNamedOnnxValue(BinaryReader reader) {
            // name
            var name = reader.ReadString();
            // dtype
            var dtype = (TensorElementType)reader.ReadInt32();
            // rank
            var rank = reader.ReadInt32();
            // shape
            int[] shape = new int[rank];
            for (var i = 0; i < rank; ++i) {
                shape[i] = reader.ReadInt32();
            }
            // size
            var size = reader.ReadInt32();
            NamedOnnxValue namedOnnxValue;
            switch (dtype) {
                case TensorElementType.Float: {
                    var tensor = DeserializeTensor<float>(reader, size, sizeof(float), shape);
                    namedOnnxValue = NamedOnnxValue.CreateFromTensor(name, tensor);
                    break;
                }
                case TensorElementType.UInt8: {
                    var tensor = DeserializeTensor<byte>(reader, size, sizeof(byte), shape);
                    namedOnnxValue = NamedOnnxValue.CreateFromTensor(name, tensor);
                    break;
                }
                case TensorElementType.Int8: {
                    var tensor = DeserializeTensor<sbyte>(reader, size, sizeof(sbyte), shape);
                    namedOnnxValue = NamedOnnxValue.CreateFromTensor(name, tensor);
                    break;
                }
                case TensorElementType.UInt16: {
                    var tensor = DeserializeTensor<ushort>(reader, size, sizeof(ushort), shape);
                    namedOnnxValue = NamedOnnxValue.CreateFromTensor(name, tensor);
                    break;
                }
                case TensorElementType.Int16: {
                    var tensor = DeserializeTensor<short>(reader, size, sizeof(short), shape);
                    namedOnnxValue = NamedOnnxValue.CreateFromTensor(name, tensor);
                    break;
                }
                case TensorElementType.Int32: {
                    var tensor = DeserializeTensor<int>(reader, size, sizeof(int), shape);
                    namedOnnxValue = NamedOnnxValue.CreateFromTensor(name, tensor);
                    break;
                }
                case TensorElementType.Int64: {
                    var tensor = DeserializeTensor<long>(reader, size, sizeof(long), shape);
                    namedOnnxValue = NamedOnnxValue.CreateFromTensor(name, tensor);
                    break;
                }
                case TensorElementType.String: {
                    // string tensor
                    Tensor<string> tensor = new DenseTensor<string>(size);
                    for (var i = 0; i < size; ++i) {
                        tensor[i] = reader.ReadString();
                    }
                    tensor = tensor.Reshape(shape);
                    namedOnnxValue = NamedOnnxValue.CreateFromTensor(name, tensor);
                    break;
                }
                case TensorElementType.Bool: {
                    var tensor = DeserializeTensor<bool>(reader, size, sizeof(bool), shape);
                    namedOnnxValue = NamedOnnxValue.CreateFromTensor(name, tensor);
                    break;
                }
                case TensorElementType.Float16: {
                    var tensor = DeserializeTensor<Float16>(reader, size, sizeof(ushort), shape);
                    namedOnnxValue = NamedOnnxValue.CreateFromTensor(name, tensor);
                    break;
                }
                case TensorElementType.Double: {
                    var tensor = DeserializeTensor<double>(reader, size, sizeof(double), shape);
                    namedOnnxValue = NamedOnnxValue.CreateFromTensor(name, tensor);
                    break;
                }
                case TensorElementType.UInt32: {
                    var tensor = DeserializeTensor<uint>(reader, size, sizeof(uint), shape);
                    namedOnnxValue = NamedOnnxValue.CreateFromTensor(name, tensor);
                    break;
                }
                case TensorElementType.UInt64: {
                    var tensor = DeserializeTensor<ulong>(reader, size, sizeof(ulong), shape);
                    namedOnnxValue = NamedOnnxValue.CreateFromTensor(name, tensor);
                    break;
                }
                case TensorElementType.BFloat16: {
                    var tensor = DeserializeTensor<BFloat16>(reader, size, sizeof(ushort), shape);
                    namedOnnxValue = NamedOnnxValue.CreateFromTensor(name, tensor);
                    break;
                }
                case TensorElementType.Complex64:
                case TensorElementType.Complex128:
                case TensorElementType.DataTypeMax:
                default:
                    throw new NotSupportedException($"[TensorCache] Unsupported tensor element type: {dtype}.");
            }

            return namedOnnxValue;
        }

        private static Tensor<T> DeserializeTensor<T>(BinaryReader reader, int size, int typeSize, ReadOnlySpan<int> shape)
        {
            var bytes = reader.ReadBytes(size * typeSize);
            var data = new T[size];
            Buffer.BlockCopy(bytes, 0, data, 0, bytes.Length);
            Tensor<T> tensor = new DenseTensor<T>(data, shape);
            return tensor;
        }
    }
}
