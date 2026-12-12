namespace Survival;

/// What a day came to: each member's, and the camp pile's food and fuel at dawn and at dusk.
public sealed record BandDay(long Began, long Dusk, IReadOnlyList<PersonDay> People, double FoodKcalBefore, double FoodKcalAfter,
    double FuelKgBefore, double FuelKgAfter);
