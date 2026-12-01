using Jumbo.Shared.Dtos;
using Microsoft.ML;
using Microsoft.ML.Data;

namespace Jumbo.Api.Services;

// Understands what a learner typed to the adviser: ML.NET text classification (character and word n-grams + multiclass logistic regression),
// trained in memory from AdvisorTrainingData in about a second the first time it is needed. It runs inside the API: the text of a question
// never goes to another service. Character n-grams on purpose: Russian, Uzbek and Turkish change the endings of words, so "takrorlay",
// "takrorlash" and "takrorlayman" must look alike.
public class AdvisorIntentModel
{
    /// <summary>Below this probability the question counts as not understood.</summary>
    public const float MinConfidence = 0.35f;

    private class Row
    {
        public string Label { get; set; } = string.Empty;
        public string Text { get; set; } = string.Empty;
    }

    private class Prediction
    {
        [ColumnName("PredictedLabel")] public string Intent { get; set; } = string.Empty;
        public float[] Score { get; set; } = [];
    }

    private readonly Lazy<(MLContext Context, PredictionEngine<Row, Prediction> Engine)> _model = new(Train, LazyThreadSafetyMode.ExecutionAndPublication);
    private readonly object _gate = new();

    /// <summary>The intent of the question and how sure the model is (0..1). A question that is empty or not understood is "unknown".</summary>
    public (string Intent, float Confidence) Classify(string? text)
    {
        var normalized = Normalize(text);
        if (normalized.Length == 0) return (AdvisorIntents.Unknown, 0);

        Prediction p;
        lock (_gate) p = _model.Value.Engine.Predict(new Row { Text = normalized });

        var confidence = p.Score.Length == 0 ? 0 : p.Score.Max();
        return confidence < MinConfidence || !AdvisorIntents.All.Contains(p.Intent) ? (AdvisorIntents.Unknown, confidence) : (p.Intent, confidence);
    }

    /// <summary>Lower case, the apostrophes of Uzbek written in one way, no punctuation: the same for the training phrases and for a question.</summary>
    public static string Normalize(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return string.Empty;
        var chars = text.Trim().ToLowerInvariant()
            .Replace('’', '\'').Replace('ʻ', '\'').Replace('ʼ', '\'').Replace('`', '\'').Replace('‘', '\'')
            .Select(c => char.IsLetterOrDigit(c) || c == '\'' ? c : ' ').ToArray();
        return string.Join(' ', new string(chars).Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    private static (MLContext, PredictionEngine<Row, Prediction>) Train()
    {
        var ml = new MLContext(seed: 7);
        var rows = AdvisorTrainingData.Rows.Select(r => new Row { Label = r.Intent, Text = Normalize(r.Text) }).ToList();
        var data = ml.Data.LoadFromEnumerable(rows);

        var pipeline = ml.Transforms.Conversion.MapValueToKey("Key", nameof(Row.Label))
            .Append(ml.Transforms.Text.FeaturizeText("Features", new Microsoft.ML.Transforms.Text.TextFeaturizingEstimator.Options
            {
                WordFeatureExtractor = new Microsoft.ML.Transforms.Text.WordBagEstimator.Options { NgramLength = 2 },
                CharFeatureExtractor = new Microsoft.ML.Transforms.Text.WordBagEstimator.Options { NgramLength = 4 },
                CaseMode = Microsoft.ML.Transforms.Text.TextNormalizingEstimator.CaseMode.Lower,
            }, nameof(Row.Text)))
            // one thread on purpose: with several the training is not repeatable and a question near the threshold could be understood on one start and not on the next
            .Append(ml.MulticlassClassification.Trainers.SdcaMaximumEntropy(new Microsoft.ML.Trainers.SdcaMaximumEntropyMulticlassTrainer.Options { LabelColumnName = "Key", FeatureColumnName = "Features", NumberOfThreads = 1 }))
            .Append(ml.Transforms.Conversion.MapKeyToValue("PredictedLabel"));

        var model = pipeline.Fit(data);
        return (ml, ml.Model.CreatePredictionEngine<Row, Prediction>(model));
    }
}
