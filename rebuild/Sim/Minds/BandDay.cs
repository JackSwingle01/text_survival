namespace Survival;

/// What a day came to: each member's, the camp pile's food and fuel at dawn and at dusk, and who died in the night after.
public sealed record BandDay(long Began, IReadOnlyList<PersonDay> People, double FoodKcalBefore, double FoodKcalAfter,
    double FuelKgBefore, double FuelKgAfter, IReadOnlyList<PersonDay>? Night = null);
