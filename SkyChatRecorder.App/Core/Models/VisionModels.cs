namespace SkyChatRecorder.Core.Models;
public sealed record VisionMessage(SpeakerRole Speaker,string Text,OcrConfidence Confidence);
public sealed record VisionResult(string SceneType,IReadOnlyList<VisionMessage> Messages);
public sealed record ImportedImage(string Path,string Sha256,DateTimeOffset ObservedAt,long Suffix,string TimeSourceNote);
