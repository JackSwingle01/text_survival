namespace Survival;

/// GLOSSARY: Technology. One row of technologies.json: the recipes naming it are made only by a person who knows it.
public sealed record Technology(string Id, string Name, int StudyMinutes);
