Last modified: 2026-01-03

# Body and Damage System

*Created: 2024-11*
*Last Updated: 2026-01-03*

Body hierarchy (Region → Tissue → Organ), capacity system, body composition (fat/muscle), damage processing, and healing mechanics.

## Table of Contents

- [Body Hierarchy](#body-hierarchy)
- [Body Parts and Structure](#body-parts-and-structure)
- [Capacity System](#capacity-system)
- [Capacities vs Abilities](#capacities-vs-abilities)
- [Body Composition](#body-composition)
- [Damage System](#damage-system)
- [Healing Mechanics](#healing-mechanics)
- [Best Practices](#best-practices)

---

## Body Hierarchy

The body system uses hierarchical composition:

```
Body
└── BodyRegion (Head, Torso, Arms, Legs)
    └── Tissue (Skin, Muscle, Bone)
        └── Organ (Brain, Heart, Lungs, etc.)
```

### Example Structure

```csharp
Torso (BodyRegion)
├── Skin (Tissue)
├── Muscle (Tissue)
├── Bone (Ribs, Tissue)
├── Heart (Organ)
└── Lungs (Organ)
```

**Key Files:**
- `Bodies/Body.cs` - Main body class
- `Bodies/BodyPart.cs` - Individual body part
- `Bodies/DamageProcessor.cs` - Damage calculation and propagation
- `Bodies/Capacities.cs` - Capacity definitions

---

## Body Parts and Structure

### Body Part Properties

```csharp
public class BodyPart
{
    public string Name { get; set; }
    public double MaxHealth { get; set; }
    public double CurrentHealth { get; set; }
    public BodyPartType Type { get; set; }  // Region, Tissue, Organ
    public List<BodyPart> SubParts { get; set; }
    public Dictionary<string, double> CapacityContributions { get; set; }
}
```

### Body Part Types

- **BodyRegion**: Major body areas (Head, Torso, Arms, Legs)
- **Tissue**: Structural layers (Skin, Muscle, Bone, Fat)
- **Organ**: Vital organs (Brain, Heart, Lungs, Liver, etc.)

### Creating Body Structure

```csharp
public static Body CreateHumanBody()
{
    var body = new Body();

    // Create head
    var head = new BodyPart("Head", BodyPartType.Region);
    head.AddSubPart(new BodyPart("Skull", BodyPartType.Tissue));
    head.AddSubPart(new BodyPart("Brain", BodyPartType.Organ)
    {
        CapacityContributions = new()
        {
            { CapacityNames.Consciousness, 1.0 },
            { CapacityNames.Manipulation, 0.5 }
        }
    });

    body.AddPart(head);
    return body;
}
```

---

## Capacity System

Capacities represent functional abilities derived from body part health.

### Core Capacities

```csharp
public static class CapacityNames
{
    public const string Moving = "Moving";
    public const string Manipulation = "Manipulation";
    public const string Consciousness = "Consciousness";
    public const string Sight = "Sight";
    public const string Hearing = "Hearing";
    public const string BloodPumping = "BloodPumping";
    public const string Breathing = "Breathing";
}
```

### Capacity Calculation

Capacities are calculated from body part health and condition:

**Implementation:** `Bodies/CapacityCalculator.cs`

#### How It Works

1. **Base Capacities** - Summed from all body parts (organs provide specific capacities)
2. **Condition Multipliers** - Averaged from all tissues AND organs in each region
3. **Final Capacity** - Base capacity × Average condition multiplier

#### Key Formulas

```csharp
// 1. Sum base capacities from organs and tissues
var baseCapacities = new CapacityContainer();
foreach (var organ in region.Organs)
    baseCapacities += organ.GetBaseCapacities();
foreach (var tissue in region.Tissues)
    baseCapacities += tissue.GetBaseCapacities();

// 2. Average condition multipliers (includes organs!)
var allParts = tissues.Concat(organs).ToList();
var allMultipliers = allParts.Select(p => p.GetConditionMultipliers()).ToList();
var avgMultipliers = AverageCapacityContainers(allMultipliers);

// 3. Apply multipliers to base capacities
return baseCapacities.ApplyMultipliers(avgMultipliers);
```

#### Organ Condition Scaling

**IMPORTANT:** Organs scale their capacity contributions based on their condition (as of 2025-11-02 bug fix).

```csharp
// In Organ.cs - GetConditionMultipliers()
public override CapacityContainer GetConditionMultipliers()
{
    var multipliers = CapacityContainer.GetBaseCapacityMultiplier(); // All 1.0

    // Scale only the capacities this organ provides
    foreach (var capacityName in CapacityNames.All)
    {
        if (_baseCapacities.GetCapacity(capacityName) > 0)
        {
            multipliers.SetCapacity(capacityName, Condition); // 0.0-1.0
        }
    }

    return multipliers;
}
```

**Examples:**
- Heart at 50% condition → 50% blood pumping contribution
- Destroyed lung (0% condition) → 0% breathing contribution from that lung
- Healthy brain (100% condition) → 100% consciousness contribution

**Paired Organs:**
- One destroyed lung: Breathing capacity = average of (0.0 from destroyed + 1.0 from healthy + tissue conditions)
- Result: ~50-60% breathing capacity (other lung still works!)

#### Tissue Condition Scaling

Tissues (skin/muscle/bone) also scale their contributions:

```csharp
// Muscle primarily affects movement and manipulation
public override CapacityContainer GetConditionMultipliers()
{
    return new CapacityContainer
    {
        Moving = Condition,        // Direct scaling
        Manipulation = Condition,  // Direct scaling
        Breathing = 0.8 + (Condition * 0.2),  // Minimal impact
        // Other capacities get minimal/no impact
    };
}
```

### Using Capacities

```csharp
// Check if player can move
var movingCapacity = player.Body.GetCapacityValue(CapacityNames.Moving);
if (movingCapacity < 0.3)
{
    Output.WriteLine("You're too injured to move!");
    return;
}

// Calculate speed based on capacity
var baseSpeed = 5.0;
var actualSpeed = baseSpeed * movingCapacity;

// Check consciousness
if (player.Body.GetCapacityValue(CapacityNames.Consciousness) < 0.1)
{
    Output.WriteLine("You lose consciousness!");
    player.Die();
}
```

---

## Capacities vs Abilities

**Capacities** are raw body function measurements (0-1):
- Internal to the body system
- Used for threshold/impairment checks
- Pure physiological state
- Examples: "Is consciousness < 0.3?" (incapacitated), "Is manipulation < 0.6?" (impaired)

**Abilities** are context-aware performance measurements:
- Incorporate capacities PLUS environmental factors
- Used for performance calculations
- Consider: darkness, wetness, encumbrance, vitality
- Examples: Speed (encumbrance), Perception (darkness), Dexterity (wetness + darkness)

**Rule of thumb**: If checking a threshold for availability/impairment, use Capacity. If calculating performance/effectiveness, use Ability.

### Example: Manipulation vs Dexterity

```csharp
// THRESHOLD CHECK - Use Capacity
var capacities = player.GetCapacities();
if (AbilityCalculator.IsManipulationImpaired(capacities.Manipulation))
{
    Output.WriteLine("Your hands are too injured to work!");
    return;
}

// PERFORMANCE CALCULATION - Use Ability
var context = AbilityContext.FromFullContext(player, inventory, location, hour);
double dexterity = player.GetDexterity(context);
double craftingTime = baseTime * (2.0 - dexterity);  // Scales with performance
```

The distinction prevents double-dipping: Dexterity already incorporates Manipulation capacity, so using both would incorrectly compound the same impairment.

For detailed Ability documentation, see [2026-01-03-abilities-system.md](2026-01-03-abilities-system.md).

---

## Body Composition

Body tracks fat and muscle mass dynamically.

### Composition Properties

```csharp
public class Body
{
    public double FatKg { get; set; }
    public double MuscleKg { get; set; }
    public double TotalWeight => FatKg + MuscleKg + BoneWeight;

    public double FatPercentage => FatKg / TotalWeight;
    public double MusclePercentage => MuscleKg / TotalWeight;
}
```

### Composition Effects

```csharp
// Fat increases cold resistance
var coldResistance = BaseColdResistance + (body.FatPercentage * 0.3);

// Muscle increases strength capacity
var strength = BaseStrength * (1 + body.MusclePercentage * 0.5);

// Both affect vitality
var vitality = (body.FatPercentage * 0.4) + (body.MusclePercentage * 0.6);

// Weight affects speed
var speedPenalty = Math.Max(0, (body.TotalWeight - OptimalWeight) * 0.01);
var actualSpeed = BaseSpeed * (1 - speedPenalty);
```

### Changing Composition

```csharp
// Consume calories to gain fat/muscle
public void ConsumeCalories(double calories)
{
    // Distribute based on activity
    if (RecentExercise)
    {
        MuscleKg += calories * 0.0001;  // Muscle building
    }
    else
    {
        FatKg += calories * 0.0001;  // Fat storage
    }
}

// Burn calories reduces fat/muscle
public void BurnCalories(double calories)
{
    // Burn fat first, then muscle
    var fatBurn = Math.Min(FatKg * 0.1, calories * 0.00008);
    FatKg -= fatBurn;

    var remainingCalories = calories - (fatBurn / 0.00008);
    if (remainingCalories > 0 && FatKg < MinFatKg)
    {
        MuscleKg -= remainingCalories * 0.00005;  // Muscle catabolism
    }
}
```

---

## Damage System

### Critical Rule: Single Entry Point

**❗ ALWAYS use `Body.Damage(DamageInfo)` - NEVER modify body parts directly!**

```csharp
// ✅ CORRECT
player.Body.Damage(new DamageInfo
{
    Amount = 15,
    DamageType = DamageType.Slashing,
    TargetRegion = BodyRegion.Torso
});

// ❌ WRONG
player.Body.GetPart("Torso").Health -= 15;  // DON'T DO THIS!
```

### DamageInfo Structure

```csharp
public class DamageInfo
{
    public double Amount { get; set; }
    public DamageType DamageType { get; set; }      // Blunt, Slashing, Piercing, etc.
    public BodyRegion TargetRegion { get; set; }    // Head, Torso, Arms, Legs
    public string SpecificPart { get; set; }        // Optional: target specific part
    public bool IgnoresArmor { get; set; }
}

public enum DamageType
{
    Blunt,      // Clubs, fists, falls
    Slashing,   // Knives, claws
    Piercing,   // Spears, teeth, arrows
    Burn,       // Fire
    Freeze,     // Extreme cold
    Poison      // Toxins
}
```

### Damage Processing Flow

```csharp
Body.Damage(DamageInfo damageInfo)
    ↓
DamageProcessor.DamageBody(Body body, DamageInfo info)
    ↓
1. Select target body part (region → specific part)
    ↓
2. Apply armor reduction (if applicable)
    ↓
3. Calculate damage distribution
    ↓
4. Damage part and propagate to sub-parts
    ↓
5. Check for critical injuries
    ↓
6. Generate effects (bleeding, broken bones, etc.)
    ↓
7. Update capacities
```

### Damage Examples

```csharp
// Simple damage
player.Body.Damage(new DamageInfo
{
    Amount = 10,
    DamageType = DamageType.Blunt,
    TargetRegion = BodyRegion.Torso
});

// Targeted damage
player.Body.Damage(new DamageInfo
{
    Amount = 25,
    DamageType = DamageType.Slashing,
    TargetRegion = BodyRegion.Arms,
    SpecificPart = "Right Hand"
});

// Environmental damage
player.Body.Damage(new DamageInfo
{
    Amount = 5,
    DamageType = DamageType.Freeze,
    TargetRegion = BodyRegion.Legs,  // Frostbite on extremities
    IgnoresArmor = true
});

// Poison damage (affects whole body)
foreach (var region in AllRegions)
{
    player.Body.Damage(new DamageInfo
    {
        Amount = 2,
        DamageType = DamageType.Poison,
        TargetRegion = region
    });
}
```

### Damage Propagation

Damage flows through hierarchy:

```
Torso takes 20 damage (Slashing)
    ↓
Skin takes 8 damage (40% of total)
    ↓
Muscle takes 7 damage (35% of total)
    ↓
Ribs take 3 damage (15% of total)
    ↓
Heart takes 2 damage (10% of total)
```

### Critical Injuries

```csharp
// Check for critical damage
if (part.Type == BodyPartType.Organ && part.HealthPercentage < 0.3)
{
    if (part.Name == "Heart")
    {
        Output.WriteLine("Your heart is failing!");
        // Apply severe effects
        effectRegistry.AddEffect(Effects.HeartFailure());
    }
    else if (part.Name == "Brain")
    {
        Output.WriteLine("You've suffered severe head trauma!");
        effectRegistry.AddEffect(Effects.Concussion());
    }
}

// Destroyed parts
if (part.CurrentHealth <= 0)
{
    Output.WriteLine($"Your {part.Name} is destroyed!");
    part.IsDestroyed = true;

    // Remove capacity contributions
    foreach (var capacity in part.CapacityContributions.Keys)
    {
        // Recalculate capacities
    }
}
```

---

## Healing Mechanics

### Natural Healing

```csharp
public void Heal(double amount)
{
    // Heal from most critical to least
    var sortedParts = GetAllParts()
        .Where(p => !p.IsDestroyed && p.CurrentHealth < p.MaxHealth)
        .OrderBy(p => p.HealthPercentage)
        .ToList();

    double remainingHeal = amount;
    foreach (var part in sortedParts)
    {
        if (remainingHeal <= 0) break;

        double healAmount = Math.Min(remainingHeal, part.MaxHealth - part.CurrentHealth);
        part.CurrentHealth += healAmount;
        remainingHeal -= healAmount;
    }
}
```

### Rest and Recovery

```csharp
public void Rest(int minutes)
{
    // Natural healing during rest
    double healRate = 0.1 * (minutes / 60.0);  // 0.1 HP per hour

    // Bonus healing if well-fed and hydrated
    if (survivalData.CaloriesRemaining > 1000)
    {
        healRate *= 1.5;
    }

    // Reduced healing if starving
    if (survivalData.CaloriesRemaining < 200)
    {
        healRate *= 0.3;
    }

    Heal(healRate);

    // Reduce fatigue
    survivalData.Exhaustion = Math.Max(0, survivalData.Exhaustion - (minutes / 60.0) * 10);
}
```

### Healing Items

```csharp
public static Item CreateMedicinalHerb()
{
    return new ConsumableItem
    {
        Name = "Medicinal Herb",
        OnConsume = (player) =>
        {
            player.Body.Heal(15);
            Output.WriteLine("You feel better after applying the herbs.");
        }
    };
}

// Using healing item
player.Inventory.GetItem("Medicinal Herb").Consume(player);
```

---

## Best Practices

### ✅ DO: Use Single Damage Entry Point

```csharp
// Good
player.Body.Damage(damageInfo);
```

### ✅ DO: Check Capacities Before Actions

```csharp
// Good
if (player.Body.GetCapacityValue(CapacityNames.Manipulation) < 0.5)
{
    Output.WriteLine("Your hands are too injured to craft!");
    return;
}
```

### ✅ DO: Consider Body Composition

```csharp
// Good: Fat affects cold resistance
var coldResistance = 0.5 + (player.Body.FatPercentage * 0.4);
```

### ❌ DON'T: Modify Body Parts Directly

```csharp
// Bad
part.CurrentHealth -= damage;

// Good
body.Damage(damageInfo);
```

### ❌ DON'T: Forget Critical Checks

```csharp
// Bad
body.Damage(damageInfo);
// No check for death/unconsciousness

// Good
body.Damage(damageInfo);
if (body.GetCapacityValue(CapacityNames.Consciousness) < 0.1)
{
    player.Die();
}
```

### ❌ DON'T: Ignore Body Composition

```csharp
// Bad: Fixed values
var speed = 5.0;

// Good: Account for weight
var speed = 5.0 * (1 - Math.Max(0, (body.TotalWeight - 70) * 0.01));
```

---

**Related Files:**
- [2025-12-20-effects-and-injuries.md](2025-12-20-effects-and-injuries.md) — Effects and injuries
- [2025-11-01-composition-architecture.md](2025-11-01-composition-architecture.md) — Actor structure
