$utf8NoBom = New-Object System.Text.UTF8Encoding($false)

# 1. Patch OpenUtau.Core/Render/Worldline.cs (in-place)
$p1 = "OpenUtau.Core\Render\Worldline.cs"
$c1 = [IO.File]::ReadAllText($p1, $utf8NoBom)
if ($c1 -notmatch "using OpenUtau\.Core\.Util;") {
    $c1 = $c1.Replace("using OpenUtau.Core.Format;", "using OpenUtau.Core.Format;`r`nusing OpenUtau.Core.Util;")
}
$c1 = $c1.Replace("if (File.Exists(frqFile)) {", "if (FileSystemSafety.IsReadableLocalFile(frqFile)) {")
$c1 = $c1.Replace("Validate(request);", "Validate(ref request);")
$c1 = $c1.Replace("static void Validate(SynthRequest request) {", "static void Validate(ref SynthRequest request) {")
$c1 = [regex]::Replace($c1, "(?s)\s*int spBins = spEnvSrc\.shape\[1\];\r?\n\s*int presenceCutoffBin = Math\.Min\(spBins, \(int\)\(6000\.0 / \(fs / \(double\)cfg\.fft_size\)\)\);", "")
$c1 = [regex]::Replace($c1, "(?s)\s*// Brightness & Brilliance:.*?apDst\.SetAtIndex<double>\(0\.80, flatIdx\);\r?\n\s*\}\r?\n\s*\}\r?\n\s*\}", "")
$c1 = $c1.Replace("float GetAutoGain(float[] samples, double[] f0, float wavMax, int peakComp) {`r`n                float segMax =", "float GetAutoGain(float[] samples, double[] f0, float wavMax, int peakComp) {`r`n                if (samples.Length == 0 || f0.Length == 0) { return 1.0f; }`r`n                float segMax =")
$c1 = $c1.Replace(
    "spEnvOut[j] = spEnvOut[j] + segment.spEnv[segIdx] * weight;`r`n                        double wa = dirty.GetAtIndex<int>(j) == 0 ? 0.0 : (1.0 - weight);`r`n                        double wb = dirty.GetAtIndex<int>(j) == 0 ? 1.0 : weight;`r`n                        apOut[j] = apOut[j] * wa + segment.ap[segIdx] * wb;",
    "bool isFirst = dirty.GetAtIndex<int>(j) == 0;`r`n                        double wa = isFirst ? 0.0 : (1.0 - weight);`r`n                        spEnvOut[j] = isFirst ? segment.spEnv[segIdx] * weight : spEnvOut[j] * wa + segment.spEnv[segIdx] * weight;`r`n                        apOut[j] = apOut[j] * wa + segment.ap[segIdx] * (isFirst ? 1.0 : weight);"
)
$c1 = $c1.Replace("if (f0Curve != null) {`r`n                    for (int i = 0; i < totalFrames; ++i) {", "if (f0Curve != null && f0Curve.Length > 0) {`r`n                    int limit = Math.Min(totalFrames, f0Curve.Length);`r`n                    for (int i = 0; i < limit; ++i) {")
[IO.File]::WriteAllText($p1, $c1, $utf8NoBom)

# 2. Patch OpenUtau.Core/Classic/WorldlineRenderer.cs (in-place)
$p2 = "OpenUtau.Core\Classic\WorldlineRenderer.cs"
$c2 = [IO.File]::ReadAllText($p2, $utf8NoBom)
if ($c2 -notmatch "using OpenUtau\.Core\.Util;") {
    $c2 = $c2.Replace("using OpenUtau.Core.Ustx;", "using OpenUtau.Core.Ustx;`r`nusing OpenUtau.Core.Util;")
}
$c2 = $c2.Replace("if (File.Exists(wavPath) && new FileInfo(wavPath).Length >= 44) {", "if (FileSystemSafety.IsReadableLocalFile(wavPath) && new FileInfo(wavPath).Length >= 44) {")
if ($c2 -notmatch "ApplySmoothEdgeFade") {
    $c2 = $c2.Replace("                    AddDirects(phrase, resamplerItems, result);", "                    if (result.samples != null) {`r`n                        ApplySmoothEdgeFade(result.samples, 352, 441);`r`n                    }`r`n                    AddDirects(phrase, resamplerItems, result);")
    $fadeMethod = @"
        private static void ApplySmoothEdgeFade(float[] samples, int fadeInSamples, int fadeOutSamples) {
            if (samples.Length < 4) { return; }
            int inCount = Math.Min(fadeInSamples, samples.Length / 2);
            for (int i = 0; i < inCount; ++i) {
                double gain = 0.5 * (1.0 - Math.Cos(Math.PI * i / inCount));
                samples[i] = (float)(samples[i] * gain);
            }
            int outCount = Math.Min(fadeOutSamples, samples.Length / 2);
            for (int i = 0; i < outCount; ++i) {
                double gain = 0.5 * (1.0 + Math.Cos(Math.PI * i / outCount));
                samples[samples.Length - outCount + i] = (float)(samples[samples.Length - outCount + i] * gain);
            }
        }

        private static void AddDirects(RenderPhrase phrase, List<ResamplerItem> resamplerItems, RenderResult result) {
            if (result.samples == null || result.samples.Length == 0) { return; }
"@
    $c2 = $c2.Replace("        private static void AddDirects(RenderPhrase phrase, List<ResamplerItem> resamplerItems, RenderResult result) {", $fadeMethod)
    $c2 = $c2.Replace("string filePath = File.Exists(item.phone.oto.File) ? item.phone.oto.File : item.inputFile;", "string filePath = FileSystemSafety.IsReadableLocalFile(item.phone.oto.File) ? item.phone.oto.File : item.inputFile;`r`n                if (!FileSystemSafety.IsReadableLocalFile(filePath)) { continue; }")
    $c2 = $c2.Replace(
        "                    for (int i = 0; i < Math.Min(samples.Length, result.samples.Length - startPhraseIndex); ++i) {`r`n                        result.samples[startPhraseIndex + i] = samples[i];`r`n                    }",
        "                    ApplySmoothEdgeFade(samples, 220, 220);`r`n                    int srcOffset = startPhraseIndex < 0 ? -startPhraseIndex : 0;`r`n                    int dstOffset = Math.Max(0, startPhraseIndex);`r`n                    int copyLen = Math.Min(samples.Length - srcOffset, result.samples.Length - dstOffset);`r`n                    for (int i = 0; i < copyLen; ++i) {`r`n                        result.samples[dstOffset + i] = samples[srcOffset + i];`r`n                    }"
    )
}
[IO.File]::WriteAllText($p2, $c2, $utf8NoBom)

# 3. Patch OpenUtau.Test/Classic/PluginRunnerTest.cs (in-place)
$p3 = "OpenUtau.Test\Classic\PluginRunnerTest.cs"
$c3 = [IO.File]::ReadAllText($p3, $utf8NoBom)
if ($c3 -notmatch "using OpenUtau\.Core\.Format;") {
    $c3 = $c3.Replace("using OpenUtau.Core;", "using OpenUtau.Core;`r`nusing OpenUtau.Core.Format;")
    [IO.File]::WriteAllText($p3, $c3, $utf8NoBom)
}

# 4. Build, Test, Package v3.7.0 & Push to GitHub Thai_OpenUtau (Main)
$env:DOTNET_SYSTEM_GLOBALIZATION_INVARIANT = "1"
dotnet build "Thai OpenUtau.sln" -c Release --no-incremental
if ($LASTEXITCODE -ne 0) { throw "Build failed" }

$env:DOTNET_SYSTEM_GLOBALIZATION_INVARIANT = "0"
dotnet test --project "OpenUtau.Test\OpenUtau.Test.csproj" -c Release --no-build
if ($LASTEXITCODE -ne 0) { throw "Tests failed" }

cmd /c Release_Cycle.bat

git add -A
git commit -m "Release v3.7.0: Natural Worldline blending/edge-fade, strict oto ref validation & PluginRunnerTest fix"
git push origin Main