namespace Kata.Words;

/// <summary>One word of the list: the Indonesian word is shown first, the German next to it; the topic comes in both languages so a page writes it in the person's own.</summary>
public sealed record WordRow(Guid Id, string Indonesian, string German, string? Topic, string TopicDe, string TopicEn);

/// <summary>A topic with how many words it holds (a chip of the list).</summary>
public sealed record TopicRow(string Slug, string NameDe, string NameEn, int Count);

/// <summary>One form of a word: how it is made from its base word.</summary>
public sealed record WordFormRow(string Form, string Kind, string BaseWord, string Prefix, string Suffix, string Meaning);

/// <summary>The word with what the side panel shows: part of speech, topic, difficulty and the forms.</summary>
public sealed record WordDetail(WordRow Word, string PartOfSpeech, int Difficulty, IReadOnlyList<WordFormRow> Forms);

/// <param name="After">The cursor of the previous page (its <c>next</c>); null or a text that is no cursor is the start.</param>
/// <param name="Limit">How many words at most; kept between 1 and <see cref="Base.Core.PageRequest.MaxLimit"/>.</param>
/// <param name="Search">Part of the Indonesian or the German word, or null.</param>
/// <param name="Topic">The slug of a topic, or null for all.</param>
public sealed record WordsQuery(string? After = null, int Limit = Base.Core.PageRequest.DefaultLimit, string? Search = null, string? Topic = null);

/// <summary>One page of words and all topics with their counts (the chips; the sum of the counts is the number of words).</summary>
public sealed record WordList(Base.Core.Page<WordRow> Words, IReadOnlyList<TopicRow> Topics);
