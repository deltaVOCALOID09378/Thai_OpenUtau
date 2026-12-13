#nullable enable
using System.Collections.Generic;
using System.IO;
using System.Text;
using OpenUtau.Core;

//Instead of using Enunu/EnunuConfig.cs, we created a copy to add EnunuOnnx-specific features
//without potentially breaking the existing Enunu Phonemizers and renderers.
namespace OpenUtau.Plugin.Builtin.EnunuOnnx {
    class EnunuConfig {
        public string tablePath = string.Empty;
        public string questionPath = string.Empty;
        public int sampleRate;
        public double framePeriod;
        public string modelDir = string.Empty;
        public string statsDir = string.Empty;
        public EnunuDurationConfig duration = new();
        public EnunuTimelagConfig timelag = new();

        public static EnunuConfig Load(string configPath, Encoding? encoding = null) {
            encoding = encoding ?? Encoding.UTF8;
            var configTxt = File.ReadAllText(configPath, encoding);
            RawEnunuConfig config = Yaml.DefaultDeserializer.Deserialize<RawEnunuConfig>(configTxt);
            return config.Convert();
        }
    }


    class EnunuTimelagConfig {
        public string checkpoint = string.Empty;
        public List<int> allowedRange = new();
        public List<int> allowedRangeRest = new();
    }
    class EnunuDurationConfig {
        public string checkpoint = string.Empty;

    }

    class RawEnunuConfig {
        public string tablePath = string.Empty;
        public string questionPath = string.Empty;
        public int sampleRate = 0;
        public double framePeriod = 0;
        public string modelDir = string.Empty;
        public string statsDir = string.Empty;
        public EnunuDurationConfig duration = new();
        public EnunuTimelagConfig timelag = new();

        public EnunuConfig Convert() {
            EnunuConfig enunuConfig = new EnunuConfig();
            enunuConfig.tablePath = this.tablePath;
            enunuConfig.questionPath = this.questionPath;
            enunuConfig.sampleRate = this.sampleRate;
            enunuConfig.framePeriod = this.framePeriod;
            enunuConfig.duration = this.duration;
            enunuConfig.modelDir = this.modelDir;
            enunuConfig.statsDir = this.statsDir;
            enunuConfig.timelag = this.timelag;
            return enunuConfig;
        }
    }
}
