using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Portfolio.Application.Ai;
using Portfolio.Application.Knowledge;

namespace Portfolio.Tests.Conversations;

/// <summary>Synthetic bilingual corpus. No entry describes a real project, person or unpublished fact.</summary>
internal sealed class SyntheticCorpus : IPublishedKnowledgeReader, ISemanticPublishedKnowledgeReader
{
    public static readonly string[] Projects = ["Alpha", "Beta", "Gamma", "Delta", "Zeta", "Eta", "Theta"];
    private readonly List<PublishedPassage> _passages = [];
    private readonly HashSet<Guid> _unpublished = [];

    public SyntheticCorpus()
    {
        for (var index = 0; index < Projects.Length; index++)
        {
            AddProject(Projects[index], namesProjectInEveryPassage: index % 2 == 1);
        }

        AddProject("Epsilon", namesProjectInEveryPassage: true);
        Withdraw("Epsilon");
        Add("Roadmap", "en", "private", "The private roadmap describes an unannounced synthetic launch.");
        Add("Roadmap", "es", "private", "La hoja de ruta privada describe un lanzamiento sintético no anunciado.");
        Withdraw("Roadmap");
        foreach (var document in new[] { "first", "second" })
        {
            Add("Release notes", "en", "notes", $"Release notes for the {document} synthetic edition.", document);
            Add("Notas de versión", "es", "notes", $"Notas de versión de la edición sintética {document}.", document);
        }
    }

    public static Guid PassageId(string title, string locale, string part, string document = "") =>
        Identifier($"passage/{title}/{document}/{locale}/{part}");

    public static Guid DocumentId(string title, string locale, string document = "") =>
        Identifier($"document/{title}/{document}/{locale}");

    public void Withdraw(string title)
    {
        _unpublished.Add(DocumentId(title, "en"));
        _unpublished.Add(DocumentId(title, "es"));
    }

    // Mirrors the production SQL: any-term match on passage text, ranked by distinct matches and frequency.
    public Task<IReadOnlyList<PublishedPassage>> SearchAsync(
        string normalizedQuery, string locale, int limit, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var terms = Words(normalizedQuery).Distinct().ToArray();
        return Task.FromResult<IReadOnlyList<PublishedPassage>>(Published(locale)
            .Select(passage => (Passage: passage, Words: Words(passage.Text).ToArray()))
            .Select(entry => (entry.Passage, Matched: terms.Count(term => entry.Words.Contains(term)),
                Frequency: entry.Words.Count(word => terms.Contains(word))))
            .Where(entry => entry.Matched > 0)
            .OrderByDescending(entry => entry.Matched).ThenByDescending(entry => entry.Frequency)
            .ThenBy(entry => entry.Passage.Id)
            .Take(limit).Select(entry => entry.Passage).ToArray());
    }

    public Task<PublishedPassage?> FetchAsync(Guid chunkId, CancellationToken cancellationToken) =>
        Task.FromResult(_passages.SingleOrDefault(passage =>
            passage.Id == chunkId && !_unpublished.Contains(passage.DocumentId)));

    public Task<IReadOnlyList<PublishedKnowledgeItem>> SearchAsync(
        EmbeddedVector query, string locale, int limit, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult<IReadOnlyList<PublishedKnowledgeItem>>(Published(locale)
            .OrderByDescending(passage => EmbeddingCompatibility.CosineSimilarity(
                new EmbeddedVector(query.Model, TrigramEmbeddingProvider.Vectorize(passage.Text)), query))
            .ThenBy(passage => passage.Id)
            .Take(limit)
            .Select(passage => new PublishedKnowledgeItem(passage.Id, passage.DocumentId, passage.RevisionId,
                passage.Title, passage.Locale, passage.Text))
            .ToArray());
    }

    private IEnumerable<PublishedPassage> Published(string locale) =>
        _passages.Where(passage => passage.Locale == locale && !_unpublished.Contains(passage.DocumentId));

    private void AddProject(string name, bool namesProjectInEveryPassage)
    {
        var english = namesProjectInEveryPassage ? $"In {name}, the" : "The";
        var spanishPlural = namesProjectInEveryPassage ? $"En {name}, las" : "Las";
        var spanishSingular = namesProjectInEveryPassage ? $"En {name}, la" : "La";
        Add(name, "en", "overview", $"{name} is a synthetic project that organises sample records.");
        Add(name, "es", "overview", $"{name} es un proyecto sintético que organiza registros de ejemplo.");
        Add(name, "en", "technologies", $"{english} technologies are React, PostgreSQL and {name}Kit.");
        Add(name, "es", "technologies", $"{spanishPlural} tecnologías son React, PostgreSQL y {name}Kit.");
        Add(name, "en", "architecture", $"{english} architecture separates ports from adapters.");
        Add(name, "es", "architecture", $"{spanishSingular} arquitectura separa puertos de adaptadores.");
        if (name == "Beta")
        {
            Add(name, "en", "ai", "Artificial intelligence ranks the sample records.");
            Add(name, "es", "ai", "La inteligencia artificial ordena los registros de ejemplo.");
        }
    }

    private void Add(string title, string locale, string part, string text, string document = "") =>
        _passages.Add(new PublishedPassage(PassageId(title, locale, part, document), DocumentId(title, locale, document),
            Identifier($"revision/{title}/{document}/{locale}"), title, locale, 0, text, DateTime.UnixEpoch));

    private static IEnumerable<string> Words(string value) =>
        new string(value.ToLowerInvariant().Select(character => char.IsLetterOrDigit(character) ? character : ' ').ToArray())
            .Split(' ', StringSplitOptions.RemoveEmptyEntries);

    private static Guid Identifier(string key) => new(SHA256.HashData(Encoding.UTF8.GetBytes(key))[..16]);
}

/// <summary>Deterministic lexical-overlap embedding; it approximates similarity without any model.</summary>
internal sealed class TrigramEmbeddingProvider : IEmbeddingProvider
{
    private const int Dimensions = 512;

    public EmbeddingModelDescriptor Model { get; } = new("synthetic-trigram", "v1", Dimensions);

    public int MaximumBatchSize => 16;

    public Task<EmbeddingResult> EmbedAsync(EmbeddingRequest request, CancellationToken cancellationToken) =>
        Task.FromResult(EmbeddingResult.Success(Model, request.Inputs.Select(Vectorize).ToArray(), AiUsage.None));

    public static IReadOnlyList<float> Vectorize(string text)
    {
        var vector = new float[Dimensions];
        var folded = $"  {SyntheticText.Fold(text)}  ";
        for (var index = 0; index + 3 <= folded.Length; index++)
        {
            var bucket = 17;
            foreach (var character in folded.AsSpan(index, 3))
            {
                bucket = unchecked(bucket * 31 + character);
            }

            vector[(bucket & int.MaxValue) % Dimensions]++;
        }

        return vector;
    }
}

internal static class SyntheticText
{
    public static string Fold(string value) => string.Concat(value.Normalize(NormalizationForm.FormKD)
        .Where(character => CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark))
        .ToLowerInvariant();

    public static bool Mentions(string text, string term) =>
        Fold(text).Split([' ', ',', '.', '?', '¿', '\'', ':', '!', '¡'], StringSplitOptions.RemoveEmptyEntries)
            .Contains(Fold(term));
}

/// <summary>
/// Extractive stand-in for a model. It sees only the provider request, never the expected result, and
/// resolves an unnamed subject from the supplied focus or recent turns as a capable model would.
/// </summary>
internal static class ExtractiveGenerator
{
    private static readonly (string[] Cues, string[] Keywords)[] Facets =
    [
        (["technolog", "tecnolog"], ["technologies", "tecnologias"]),
        (["architect", "arquitect"], ["architecture", "arquitectura"]),
        (["artificial", "ai capabilities"], ["artificial"]),
        (["revenue", "facturacion"], ["revenue", "facturacion"]),
        (["release notes", "notas de version"], ["edition", "edicion"])
    ];

    public static Task<LanguageModelResult> AnswerAsync(LanguageModelRequest request)
    {
        var question = SyntheticText.Fold(request.Question);
        if (question.Contains("weather", StringComparison.Ordinal) || question.Contains("tiempo hace", StringComparison.Ordinal))
        {
            return Result(AssistantAnswerKind.OutOfScope, []);
        }

        var keywords = Facets.FirstOrDefault(facet => facet.Cues.Any(cue =>
            question.Contains(cue, StringComparison.Ordinal))).Keywords;
        var candidates = keywords is null
            ? request.Evidence.Where(item => SyntheticText.Mentions(item.Text, item.Title))
            : request.Evidence.Where(item => keywords.Any(keyword => SyntheticText.Mentions(item.Text, keyword)));
        var subjects = Subjects(request);
        if (subjects.Length > 0)
        {
            candidates = candidates.Where(item => subjects.Contains(item.Title));
        }
        else if (SyntheticText.Mentions(question, "it") || SyntheticText.Mentions(question, "earlier") ||
            SyntheticText.Mentions(question, "anterior") || SyntheticText.Mentions(question, "usa"))
        {
            return Result(AssistantAnswerKind.InsufficientKnowledge, []);
        }

        var cited = candidates.ToArray();
        return Result(cited.Length == 0 ? AssistantAnswerKind.InsufficientKnowledge : AssistantAnswerKind.Supported, cited);
    }

    private static string[] Subjects(LanguageModelRequest request)
    {
        var named = Named(request.Question);
        if (named.Length == 0 && request.Focus.Count > 0)
        {
            return [.. request.Focus];
        }

        if (named.Length > 0 || !IsReference(request.Question))
        {
            return named;
        }

        return request.Turns.Reverse().Select(turn => Named(turn.Text)).FirstOrDefault(names => names.Length > 0) ?? [];
    }

    private static bool IsReference(string question) =>
        new[] { "it", "its", "that", "su", "usa", "ese" }.Any(term => SyntheticText.Mentions(question, term));

    private static string[] Named(string text) =>
        [.. SyntheticCorpus.Projects.Append("Epsilon").Where(name => SyntheticText.Mentions(text, name) ||
            SyntheticText.Mentions(text, name + "'s"))];

    private static Task<LanguageModelResult> Result(AssistantAnswerKind kind, LanguageModelEvidence[] cited) =>
        Task.FromResult(LanguageModelResult.Success(kind,
            string.Join(" ", cited.Select(item => $"{item.Title}: {item.Text}")),
            cited.Select(item => item.Id).ToArray(), AiUsage.None));
}
