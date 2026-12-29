namespace Portfolio.Application.Conversations;

public enum QuestionFacet
{
    Overview,
    Technologies,
    Architecture,
    Ai,
    Experience,
    Other
}

public enum SubjectReference
{
    None,

    /// <summary>A facet or continuation without any subject, for example "And the architecture?" or "Tell me more".</summary>
    Elliptical,

    /// <summary>A Spanish verb or possessive whose subject is omitted.</summary>
    Implied,
    Singular,
    Plural,
    Earlier
}

/// <summary>Deterministic bilingual reading of one visitor question. It never leaves the server.</summary>
public sealed class ConversationQuestion
{
    private static readonly HashSet<string> FunctionWords = Set("""
        a an the is are was were be been do does did done has have had can could would should will of in on at to for from
        with by about and or but so if then than as into what which who when where why how there here me us we i let lets
        please tell show give explain describe say see look more also too very much many any some no not yes ok okay thanks
        now again back going return s t m re ve ll d use uses used using build builds built make makes made create created
        choose chose chosen pick picked solve solves solved write wrote written start started finish finished
        develop developed work works worked help helps app application system product detail details info information one ones
        thing things main compare covered discussed explored talked seen yet else anything haven earlier previous first other
        professional personal technical project it its itself they them their theirs this that these those both
        el la los las un una unos unas es son era eran fue fueron ser del de en al por para con sin sobre y o u pero si
        entonces que cual cuales quien cuando donde porque como hay me nos mi se lo le les ha han hemos muestra muestrame dime
        cuentame hablame explica explicame describe describeme compara mas tambien muy mucho muchos algun alguna algunos algunas
        gracias vale ahora otra vez volviendo vuelve volver usa usan usar usado utiliza utilizan utilizar tiene tienen hace hacen
        elegir elegiste eligio elegido elige escribir escribiste escrito empezar empezaste terminar terminaste
        hacer hecho hizo creado desarrollado construido funciona resuelve sirve aplicacion sistema producto trabajo ayuda detalle
        detalles informacion principal visto hablado tratado explorado ver algo falta faltan queda quedan
        profesional tecnico tecnica proyecto su sus ese esa esos esas este esta estos estas aquel aquella dicho dicha ambos ambas mismo anterior previo
        primer primero otro antes
        """);

    private static readonly HashSet<string> BroadWords = Set("""
        you your yours yourself he his him saul portfolio projects everything all
        tu tus te ti usted eres tienes has conoces sabes portafolio proyectos todo todos
        """);

    private static readonly HashSet<string> GreetingWords = Set("""
        hello hi hey greetings good morning afternoon evening hola buenas buenos buen dia dias tardes noches saludos
        """);

    private static readonly HashSet<string> GreetingOpeners = Set("hello hi hey greetings good hola buenas buenos buen saludos");

    private static readonly (QuestionFacet Facet, HashSet<string> Words)[] FacetWords =
    [
        (QuestionFacet.Overview, Set("overview summary purpose goal resumen objetivo proposito finalidad")),
        (QuestionFacet.Technologies, Set("""
            technology technologies tech stack framework frameworks language languages library libraries tool tools
            tecnologia tecnologias lenguaje lenguajes herramienta herramientas libreria librerias
            """)),
        (QuestionFacet.Architecture, Set("""
            architecture architectural design structure organised organized organise organize pattern patterns
            arquitectura diseno estructura organiza patron patrones
            """)),
        (QuestionFacet.Ai, Set("ai artificial intelligence llm ia inteligencia")),
        (QuestionFacet.Experience, Set("experience background career role experiencia trayectoria carrera puesto"))
    ];

    private static readonly string[] SingularPhrases = Phrases(
        "this|that|the same", "project|app|application|system|product|one",
        "este|esta|ese|esa|dicho|dicha|aquel|aquella|el mismo", "proyecto|aplicacion|sistema|producto");

    private static readonly string[] PluralPhrases = Phrases("those|these|both", "projects", "esos|estos|dichos|ambos", "proyectos");

    private static readonly string[] EarlierPhrases =
    [
        " earlier project ", " earlier one ", " previous project ", " previous one ", " the other project ", " the other one ",
        " first project ", " first one ", " proyecto anterior ", " el anterior ", " proyecto previo ", " el otro proyecto ",
        " el otro ", " primer proyecto ", " el primero ", " proyecto de antes "
    ];

    private static readonly string[] ExplorationPhrases =
    [
        " what else ", " anything else ", " haven t ", " have not ", " not covered ", " unexplored ", " remains ", " remaining ",
        " que mas ", " algo mas ", " falta ", " faltan ", " no hemos ", " sin explorar ", " queda ", " quedan "
    ];

    private static readonly string[] ContinuationPhrases =
    [
        " the project ", " tell me more ", " el proyecto ", " cuentame mas ", " dime mas ", " para que sirve "
    ];

    // "It" is a placeholder rather than a reference to a subject in these phrases.
    private static readonly string[] ExpletivePhrases = [" it possible ", " it true ", " it ok ", " it okay ", " it like to "];

    private static readonly HashSet<string> SingularPronouns = Set("it its itself");
    private static readonly HashSet<string> PluralPronouns = Set("they them their theirs");
    private static readonly HashSet<string> ImpliedReferences = Set("usa utiliza hace funciona resuelve");

    // In Spanish these refer to the owner as naturally as to a project ("¿Cuál es su formación?").
    private static readonly HashSet<string> SharedImpliedReferences = Set("su sus tiene");

    // Naming the whole portfolio gives a later pronoun its own antecedent.
    private static readonly HashSet<string> CatalogWords = Set("projects proyectos portfolio portafolio");

    private readonly Word[] _words;
    private readonly HashSet<string> _terms;

    private ConversationQuestion(Word[] words)
    {
        _words = words;
        _terms = [.. words.Select(word => word.Folded)];
        var text = $" {string.Join(' ', words.Select(word => word.Folded))} ";
        var named = FacetWords.Where(entry => entry.Words.Overlaps(_terms)).Select(entry => entry.Facet).ToArray();
        HasUnrecognizedTopic = words.Any(word => IsTopic(word.Folded));
        Facets = named.Length > 0 ? named : [HasUnrecognizedTopic ? QuestionFacet.Other : QuestionFacet.Overview];
        IsBroad = BroadWords.Overlaps(_terms) || named is [QuestionFacet.Experience];
        Reference = FindReference(text, IsBroad, named.Length > 0);
        IsGreeting = Reference == SubjectReference.None && named.Length == 0 && GreetingOpeners.Overlaps(_terms) &&
            words.All(word => GreetingWords.Contains(word.Folded) || FunctionWords.Contains(word.Folded));
        IsExploration = Reference == SubjectReference.None && !HasUnrecognizedTopic && ContainsAny(text, ExplorationPhrases);
    }

    public IReadOnlyList<QuestionFacet> Facets { get; }

    public SubjectReference Reference { get; }

    /// <summary>The question addresses the owner or the whole portfolio, so an unclear pronoun needs no clarification.</summary>
    public bool IsBroad { get; }

    public bool IsGreeting { get; }

    public bool IsExploration { get; }

    /// <summary>The question contains content words that are not facets, references or generic vocabulary.</summary>
    public bool HasUnrecognizedTopic { get; }

    /// <summary>Asking about a subject by name alone is an overview question, not an unrecognized one.</summary>
    public IReadOnlyList<QuestionFacet> FacetsAbout(IReadOnlyList<KnowledgeSubject> subjects)
    {
        var names = subjects.SelectMany(subject => DistinctiveWords(subject.Title)).ToHashSet();
        return Facets is [QuestionFacet.Other] && _terms.Where(IsTopic).All(names.Contains) ? [QuestionFacet.Overview] : Facets;
    }

    /// <summary>The visitor asks for the projects as a whole rather than for one subject.</summary>
    public bool AsksForCatalog => !HasUnrecognizedTopic && Reference == SubjectReference.None &&
        (_terms.Contains("projects") || _terms.Contains("proyectos"));

    public static ConversationQuestion Read(string message) => new(Split(message));

    /// <summary>
    /// Matches every distinctive title word or at least two of them. The leading word alone is enough only when the
    /// question has no other target, because titles can start with a common word such as "Cloud".
    /// </summary>
    public bool Names(KnowledgeSubject subject)
    {
        var distinctive = DistinctiveWords(subject.Title);
        if (distinctive.Length == 0)
        {
            return Split(subject.Title) is { Length: > 0 } words && words.All(word => _terms.Contains(word.Folded));
        }

        var matches = distinctive.Count(_terms.Contains);
        return matches == distinctive.Length || matches >= 2 || (_terms.Contains(distinctive[0]) && !IsBroad &&
            Reference is SubjectReference.None or SubjectReference.Elliptical);
    }

    /// <summary>Documents about one subject share its distinctive words, for example "Alpha" and "Alpha architecture".</summary>
    public static bool IsSameSubject(KnowledgeSubject left, KnowledgeSubject right)
    {
        if (left.DocumentId == right.DocumentId)
        {
            return true;
        }

        var first = DistinctiveWords(left.Title);
        var second = DistinctiveWords(right.Title);
        return first.Length == 0 || second.Length == 0
            ? string.Equals(ConversationPolicy.Fold(left.Title), ConversationPolicy.Fold(right.Title), StringComparison.Ordinal)
            : first.All(second.Contains) || second.All(first.Contains);
    }

    private SubjectReference FindReference(string text, bool isBroad, bool asksFacet)
    {
        if (!isBroad && ContainsAny(text, EarlierPhrases))
        {
            return SubjectReference.Earlier;
        }

        if (ContainsAny(text, PluralPhrases))
        {
            return SubjectReference.Plural;
        }

        if (ContainsAny(text, SingularPhrases))
        {
            return SubjectReference.Singular;
        }

        if (!ContainsAny(text, ExpletivePhrases) && FindUnnamedPronoun(SingularPronouns))
        {
            return SubjectReference.Singular;
        }

        if (FindUnnamedPronoun(PluralPronouns))
        {
            return SubjectReference.Plural;
        }

        if (isBroad)
        {
            return SubjectReference.None;
        }

        var implied = Array.FindIndex(_words, word => ImpliedReferences.Contains(word.Folded));
        if (implied >= 0 && (implied == 0 || !_words.Skip(1).Any(IsProperName)))
        {
            return SubjectReference.Implied;
        }

        if (!HasUnrecognizedTopic && SharedImpliedReferences.Overlaps(_terms))
        {
            return SubjectReference.Implied;
        }

        return !HasUnrecognizedTopic && (asksFacet || ContainsAny(text, ContinuationPhrases))
            ? SubjectReference.Elliptical
            : SubjectReference.None;
    }

    // The pronoun refers to an earlier turn only when the question itself offers no antecedent before it: a proper
    // name ("How does Beta store its records?"), the portfolio, or anything the owner is asked about.
    private bool FindUnnamedPronoun(HashSet<string> pronouns)
    {
        var position = Array.FindIndex(_words, word => pronouns.Contains(word.Folded));
        if (position < 0 || CatalogWords.Overlaps(_terms))
        {
            return false;
        }

        var preceding = _words.Take(position).ToArray();
        return !preceding.Skip(1).Any(IsProperName) &&
            !(IsBroad && preceding.Any(word => IsTopic(word.Folded) || IsFacet(word.Folded)));
    }

    private static bool IsFacet(string word) => FacetWords.Any(entry => entry.Words.Contains(word));

    private static bool IsProperName(Word word) => word.IsCapitalized && IsTopic(word.Folded);

    private static bool IsTopic(string word) =>
        word.Length > 1 && !FunctionWords.Contains(word) && !BroadWords.Contains(word) && !GreetingWords.Contains(word) &&
        !IsFacet(word);

    private static string[] DistinctiveWords(string title) =>
        [.. Split(title).Select(word => word.Folded).Where(IsTopic).Distinct()];

    private static Word[] Split(string value)
    {
        var words = new List<Word>();
        var start = -1;
        for (var index = 0; index <= value.Length; index++)
        {
            var isWordCharacter = index < value.Length && (char.IsLetterOrDigit(value[index]) ||
                char.GetUnicodeCategory(value[index]) == System.Globalization.UnicodeCategory.NonSpacingMark);
            if (isWordCharacter && start < 0)
            {
                start = index;
            }
            else if (!isWordCharacter && start >= 0)
            {
                words.Add(new Word(ConversationPolicy.Fold(value[start..index]), char.IsUpper(value[start])));
                start = -1;
            }
        }

        return [.. words];
    }

    private static bool ContainsAny(string text, string[] phrases) =>
        phrases.Any(phrase => text.Contains(phrase, StringComparison.Ordinal));

    private static HashSet<string> Set(string words) =>
        [.. words.Split([' ', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries)];

    private static string[] Phrases(params string[] pairs) =>
        [.. pairs.Chunk(2).SelectMany(pair => pair[0].Split('|')
            .SelectMany(determiner => pair[1].Split('|').Select(noun => $" {determiner} {noun} ")))];

    private readonly record struct Word(string Folded, bool IsCapitalized);
}
