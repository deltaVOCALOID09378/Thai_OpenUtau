using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Reflection;
using OpenUtau.Core.Ustx;
using OpenUtau.Core;

namespace OpenUtau.Api {
    public class PhonemizerFactory {
        public const string DiffSingerLanguage = "DiffSinger";
        public Type type = typeof(DefaultPhonemizer);
        public string name = string.Empty;
        public string tag = string.Empty;
        public string author = string.Empty;
        public string language = string.Empty;

        /// <summary>
        /// Identifies the phonemizer in projects, singer configs and preferences.
        /// Must equal <see cref="Phonemizer.Id"/> of the phonemizers it creates.
        /// </summary>
        public virtual string Id => type.FullName!;

        public virtual Phonemizer Create() {
            var phonemizer = (Activator.CreateInstance(type) as Phonemizer)
                ?? throw new InvalidOperationException($"Failed to create phonemizer instance for {type}.");
            phonemizer.Name = name;
            phonemizer.Tag = tag;
            phonemizer.Language = language;
            return phonemizer;
        }

        public override string ToString() => string.IsNullOrEmpty(author)
            ? $"[{tag}] {name}"
            : $"[{tag}] {name} (Contributed by {author})";

        private static readonly ConcurrentDictionary<Type, PhonemizerFactory> factories = new();
        private static readonly ConcurrentDictionary<string, PhonemizerFactory> registeredFactories = new();
        private static PhonemizerFactory[] orderedFactories = [];
        public static PhonemizerFactory? Get(Type type) {
            if (factories.TryGetValue(type, out var factory)) {
                return factory;
            }
            var attr = type.GetCustomAttribute<PhonemizerAttribute>();
            if (attr == null || string.IsNullOrEmpty(attr.Name) || string.IsNullOrEmpty(attr.Tag)) {
                return null;
            }
            factory = new PhonemizerFactory() {
                type = type,
                name = attr.Name,
                tag = attr.Tag,
                author = attr.Author,
                language = attr.Language,
            };
            return factories.GetOrAdd(type, factory);
        }

        public static PhonemizerFactory? Get(string id) {
            if (id == null) {
                return null;
            }
            foreach (var factory in factories.Values) {
                if (factory.Id == id) {
                    return factory;
                }
            }
            return registeredFactories.TryGetValue(id, out var registered) ? registered : null;
        }

        /// <summary>
        /// Adds a factory that is not a phonemizer type, such as a script phonemizer from a package.
        /// Call <see cref="BuildList"/> afterwards.
        /// </summary>
        public static void Register(PhonemizerFactory factory) {
            registeredFactories[factory.Id] = factory;
        }

        /// <summary>
        /// Removes a factory added with <see cref="Register"/>. Call <see cref="BuildList"/> afterwards.
        /// </summary>
        public static void Unregister(string id) {
            registeredFactories.TryRemove(id, out _);
        }

        public static void BuildList() {
            orderedFactories = factories.Values.Concat(registeredFactories.Values).OrderBy(f => f.tag).ToArray();
        }

        public static PhonemizerFactory[] GetAll() => orderedFactories;

        public static bool IsDiffSingerPhonemizer(PhonemizerFactory factory) {
            return string.Equals(factory.language, DiffSingerLanguage, StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsPhonemizerSupportedBySinger(PhonemizerFactory factory, USinger singer) {
            if (factory == null || singer == null) return false;
            // Universal Default Phonemizer is always supported
            if (factory.type?.FullName == "OpenUtau.Core.DefaultPhonemizer" ||
                string.Equals(factory.name, "Default UTAU Phonemizer", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(factory.name, "Default Phonemizer", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(factory.tag, "Default UTAU", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(factory.tag, "---", StringComparison.OrdinalIgnoreCase)) {
                return true;
            }
            // Universal DiffSinger Phonemizer is always supported on DiffSinger
            if (singer.SingerType == USingerType.DiffSinger &&
                (string.Equals(factory.name, "DiffSinger Phonemizer", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(factory.type?.Name, "DiffSingerPhonemizer", StringComparison.OrdinalIgnoreCase))) {
                return true;
            }
            // Singer default phonemizer is always supported
            if (!string.IsNullOrEmpty(singer.DefaultPhonemizer) &&
                (string.Equals(singer.DefaultPhonemizer, factory.name, StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(singer.DefaultPhonemizer, factory.type?.FullName, StringComparison.OrdinalIgnoreCase))) {
                return true;
            }

            string lang = factory.language ?? "";
            string tag = factory.tag ?? "";

            // DiffSinger voicebank check
            if (singer.SingerType == USingerType.DiffSinger) {
                var tagParts = tag.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (tagParts.Length > 0) {
                    var cleanTag = tagParts[0].Replace("+", "").Replace("/", " ");
                    foreach (var part in cleanTag.Split(' ', StringSplitOptions.RemoveEmptyEntries)) {
                        if (singer.SupportsLanguage(part)) {
                            return true;
                        }
                    }
                    string dictName = $"dsdict-{tagParts[0].ToLowerInvariant()}.yaml";
                    if (!string.IsNullOrEmpty(singer.Location) && File.Exists(Path.Combine(singer.Location, dictName))) {
                        return true;
                    }
                }
                return !string.IsNullOrEmpty(lang) && !string.Equals(lang, "UTAU", StringComparison.OrdinalIgnoreCase) && singer.SupportsLanguage(lang);
            }

            // Classic / ENUNU / other singers check
            if (!string.IsNullOrEmpty(lang) && !string.Equals(lang, "UTAU", StringComparison.OrdinalIgnoreCase) && singer.SupportsLanguage(lang)) {
                return true;
            }
            var partsClassic = tag.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (partsClassic.Length > 0) {
                var cleanTag = partsClassic[0].Replace("+", "").Replace("/", " ");
                foreach (var part in cleanTag.Split(' ', StringSplitOptions.RemoveEmptyEntries)) {
                    if (singer.SupportsLanguage(part)) {
                        return true;
                    }
                }
            }

            return false;
        }

        public static IEnumerable<PhonemizerFactory> EnumerateForSinger(USinger? singer) {
            var all = GetAll();
            if (singer == null || !singer.Found) {
                return all.Where(factory => !IsDiffSingerPhonemizer(factory));
            }
            if (!singer.Loaded) {
                singer.EnsureLoaded();
            }
            if (singer.SingerType == USingerType.DiffSinger) {
                var dsFactories = all.Where(IsDiffSingerPhonemizer);
                var supported = dsFactories.Where(factory => IsPhonemizerSupportedBySinger(factory, singer)).ToList();
                return supported.Count > 0 ? supported : dsFactories;
            }
            var classicFactories = all.Where(factory => !IsDiffSingerPhonemizer(factory));
            var supportedClassic = classicFactories.Where(factory => IsPhonemizerSupportedBySinger(factory, singer)).ToList();
            return supportedClassic.Count > 0 ? supportedClassic : classicFactories;
        }
    }

    /// <summary>The installed phonemizers, by the id a default_phonemizer key takes.</summary>
    public class PhonemizerTypeValues : IYamlValueSource {
        public IEnumerable<YamlValue> GetValues() => (PhonemizerFactory.GetAll() ?? Array.Empty<PhonemizerFactory>())
            .Select(factory => new YamlValue(factory.Id, factory.ToString()));
    }
}
