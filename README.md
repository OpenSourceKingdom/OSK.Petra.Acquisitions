# OSK.Petra.Acquisitions

A system for everything a player can acquire in a game: buying items, training units, researching upgrades and unlocking tech trees. It keeps track
of costs, requirements, limits, waiting times and queues, and gives you a view with everything a shop or building screen needs to show.

## Packages

| Package | What it contains |
|---|---|
| `OSK.Petra.Acquisitions` | The acquisition system. It doesn't depend on an engine |
| `OSK.Petra.Godot.Acquisitions` | Resources to configure acquisitions in the Godot inspector |

Costs and payments use the provisions of [OSK.Petra.Provisions](https://github.com/OpenSourceKingdom/OSK.Petra.Provisions).

## How it works

| Type | What it is |
|---|---|
| `IAcquireable` | The thing that can be acquired, such as an item, unit or upgrade. It only needs a unique id |
| `IAcquisitionDefinition` | Describes how it's acquired: the acquireable, its configuration and the choices that follow it |
| `IAcquisitionHub` | The place that offers acquisitions, such as a shop or barracks. It also hands over what was acquired |
| `IAcquirer` | Who acquires it, such as a player or a single character |
| `IAcquisitionView` | What a hub offers to an acquirer. Use it for the UI |
| `IAcquisitionSystem` | Creates the views and updates everything that takes time |

You implement the hub and the acquirer. In Godot, the definitions and acquireables are resources. Without Godot, you implement those too.

An acquisition goes through these steps:

1. Get a view for a hub and an acquirer, and start one of its choices with the provisions the acquirer has.
2. The system checks the limits, the requirements and the cost.
3. Without a hold, it's acquired immediately. With a hold, such as a timer, it's in progress or waits in the queue until there's room.
4. The hub's `ProcessAcquisition` is called when it's acquired, and also when it's cancelled or blocked.

## Getting started

Register the system with `AddAcquisitions`, or with `AddGodotAcquisitions` in Godot:

```csharp
services.AddGodotAcquisitions();
```

Create the acquirer:

```csharp
public class Player(int playerId, int teamId) : IAcquirer
{
    public int OwnerId => playerId;
    public int TeamId => teamId;
    public Guid? Id => null; // Only needed for a specific character

    public ProvisionSet Wallet { get; } = new();
}
```

Create the hub:

```csharp
public class Barracks(Player player, IAcquisitionDefinition[] units) : IAcquisitionHub
{
    public int OwnerId => player.OwnerId;
    public Guid Id { get; } = Guid.NewGuid();
    public Guid GroupId { get; } = Guid.NewGuid();
    public AcquisitionHubConfiguration Configuration { get; } = new() { MaxConcurrentAcquisitions = 1, MaxPendingAcquisitions = 5 };

    public IEnumerable<IAcquisitionDefinition> GetAcquisitions() => units;

    public void ProcessAcquisition(AcquisitionCompleteContext context)
    {
        if (context.Success)
        {
            SpawnUnit(context.Acquireable);
        }
        else
        {
            player.Wallet.Add(context.UsedProvisions); // Cancelled or blocked, so refund it
        }
    }

    private void SpawnUnit(IAcquireable unit) { /* ... */ }
}
```

Then show the choices, and start one when the player selects it:

```csharp
public class BarracksMenu(IAcquisitionSystem acquisitions, Barracks barracks, Player player)
{
    private readonly IAcquisitionView _view = acquisitions.GetAcquisitionView(barracks, player);

    public void Refresh()
    {
        _view.Update(player.Wallet);
        foreach (var choice in _view.Acquisitions.OfType<IAcquisitionChoice>())
        {
            var canBuy = choice.IsAvailable && choice.NextExpenditure.Sufficient;
            // Show the choice, its cost, choice.TotalQueued and choice.GetProgresses()
        }
    }

    public void Buy(IAcquisitionChoice choice)
    {
        var result = choice.InitiateAcquisition(player.Wallet);
        if (result.Success)
        {
            player.Wallet.Expend(result.ExpenditureSummary.Details.Values.Select(cost => new Provision(cost.Id, cost.RequiredAmount)));
        }
    }
}
```

Finally, update the system every frame. Without this, nothing with a hold is ever acquired:

```csharp
public override void _Process(double delta) => _acquisitions.Update(TimeSpan.FromSeconds(delta));
```

Some things to know:

- `IsAvailable` is false if the requirements aren't met or the maximum amount was acquired or started. `InitiateAcquisition` fails in that case.
- **The system never takes or refunds provisions.** Take them when `Success` is true, and refund them in `ProcessAcquisition`.
- `Success` is true for the outcomes `Success` (acquired immediately) and `Delayed` (in progress or queued). Otherwise, `Outcome` tells you why it
  failed.
- Call `Update` on the view whenever the acquirer's provisions change. Until the first call, `NextExpenditure` assumes there are none.
- To start a choice that the acquirer can't afford, pass `new AcquisitionOptions { AllowInsufficientProvisions = true }`.
- Use the same acquirer object every time. Otherwise, it can't cancel what it started.

## Configuration

`AcquisitionChoiceConfiguration` has the settings for one acquireable. A limit that isn't set is unlimited:

| Setting | What it does |
|---|---|
| `Requirements` | Everything that must be met for the choice to be available |
| `MaxAcquisitionCount` | How many times the owner can acquire it. Once they're all acquired, `IsComplete` is true |
| `MaxGroupConcurrentAcquisitions` | How many can be in progress across the hub's group |
| `MaxGroupPendingAcquisitions` | How many can wait in the queue across the hub's group |
| `AcquisitionCostProvider` | Returns the cost. Without it, it's free |
| `AcquisitionHoldProvider` | Returns the hold. Without it, it's acquired immediately |

`AcquisitionHubConfiguration` has the settings for a hub: `MaxConcurrentAcquisitions`, which is 1 by default, and `MaxPendingAcquisitions`.

- **The hub's limits are counted for each acquireable.** With a limit of 1, a barracks can train one infantry and one tank at the same time.
- `MaxAcquisitionCount` also counts what is in progress or queued, in all the hubs of the owner. Cancelling makes room again.

### Costs

Implement `IAcquisitionCostProvider` to decide the cost. The context has the hub, the acquirer and the amount acquired so far, so a cost can differ
per player or character:

```csharp
public class TeamDiscount(Guid goldId, int teamId) : IAcquisitionCostProvider
{
    public IEnumerable<Provision> GetCost(HubAcquisitionContext context)
        => [new Provision(goldId, context.Acquirer.TeamId == teamId ? 50 : 100)];
}
```

### Holds

A hold delays an acquisition. `TimerHold` waits for an amount of time. For anything else, implement `IAcquisitionHold`. Its `Update` returns:

- `Active` to keep waiting
- `Released` to complete the acquisition
- `Blocked` to stop it, so the hub can refund it

```csharp
public class TrainingTime(TimeSpan time) : IAcquisitionHoldProvider
{
    public IAcquisitionHold GetHold(HubAcquisitionContext context) => new TimerHold { Timer = time };
}
```

To cancel, call `choice.CancelAcquisition()`. It cancels the last one the acquirer started, and those that are still in the queue first. The hub's
`ProcessAcquisition` gets the provisions to refund. They're also in the result, so don't refund them twice.

### Requirements

`AcquisitionDependencyRequirement` requires other things to be acquired first. For anything else, implement `IAcquisitionRequirement`:

```csharp
var requirement = new AcquisitionDependencyRequirement([new AcquisitionDependency(factory.Id, requiredAcquisitionCount: 1)]);
```

## Upgrades and tech trees

If a definition has `NextChoices`, the view has an `IAcquisitionPath` for it instead of an `IAcquisitionChoice`. Its `PathType` is:

- `Single` if each choice has at most one next choice, such as armor level 1, 2 and 3
- `Multi` if it branches, such as a tech tree

```csharp
foreach (var path in view.Acquisitions.OfType<IAcquisitionPath>())
{
    var all = path.GetChoices();
    var nextUpgrades = path.GetChoices(new AcquisitionPathSearchOptions().ExcludeUnavailable().ExcludeComplete());
    var firstTier = path.GetChoices(new AcquisitionPathSearchOptions().WithTiers(0));
}
```

- Each choice has a `Tier`, starting at 0, and its `PreviousChoices` and `NextChoices`, so you can draw the tree.
- Every search filter narrows the results. For example, `IncludeComplete` returns only the completed choices.
- In Godot, each next choice automatically requires the one before it. In your own definitions, add that requirement yourself. `NextChoices` can't
  be null there.

## Owners and groups

- What an owner has acquired is shared by all the hubs with the same `OwnerId`. An upgrade from one building also counts in the others.
- Hubs with the same `GroupId` and owner share their group limits. They all offer the acquisitions of the first hub that was added, so give hubs
  with different acquisitions their own group.
- Call `RemoveHub` when a hub is gone. This drops what it has in progress without calling `ProcessAcquisition`, so cancel that first if it must be
  refunded.
- Once the last hub of an owner is removed, the system forgets what that owner acquired.
- Give every acquireable its own id, and keep it the same. The structure of a path is stored by the id of its first acquireable, so later changes
  to its choices have no effect until the game restarts.

## Saving and loading

The system doesn't save anything itself. Keep the hub's totals in `ProcessAcquisition`, using `context.TotalAcquisitions`, and pass them to `AddHub`
before you get a view:

```csharp
acquisitions.AddHub(hub, new AcquisitionHubState
{
    HubId = hub.Id,
    ChoiceStates = new()
    {
        [armor.Id] = new AcquisitionHubChoiceState
        {
            PathId = armor.Id, // The first acquireable of the path, or the acquireable itself
            AcquireableId = armor.Id,
            TotalAcquisitions = savedTotal,
            QueueState = new AcquisitionHubQueueState()
        }
    }
});
```

- The totals of all hubs are added up, so save each owner's total with only one hub.
- To restore something that was in progress, add it to the `AcquisitionHubQueueState`. `TimerHold` has a `RemainingTime` for this.

## Godot

Create these resources in the inspector:

| Resource | What it configures |
|---|---|
| `AcquisitionDefinitionResource` | An acquisition: the acquireable, its configuration and the choices that follow it. The first two are required |
| `AcquireableResource` | What can be acquired. Extend it to add a name, icon or scene |
| `AcquisitionConfigurationResource` | The limits, requirements, cost and hold |
| `ScalingProvisionCostProviderResource` | A cost that can change with the amount acquired |
| `TimerHoldProviderResource` | A timer, which can change in the same way |
| `AcquisitionDependencyRequirementResource` | Other acquisitions that are required first |

Costs and timers change with the formulas of [OSK.Petra.Math](https://github.com/OpenSourceKingdom/OSK.Petra.Math). The formula gets the amount
acquired so far, and the scaling mode decides whether its result replaces the base value, or is added to it, multiplied with it and so on.

Extend `AcquireableResource` with your own data:

```csharp
[Tool]
[GlobalClass]
public partial class UnitResource : AcquireableResource
{
    [Export]
    public string Name { get; set; }

    [Export]
    public PackedScene Scene { get; set; }
}
```

- **Keep `[Tool]` on it.** Without it, the editor can't assign it to a definition, and loses it when the definition is saved.
- The ids are only set a moment after a resource is loaded. If you load a definition in code, wait a frame before you get a view.
- For your own costs, holds and requirements, extend `AcquisitionCostProviderResource`, `AcquisitionHoldProviderResource` or
  `AcquisitionRequirementResource`, also with `[Tool]`.

# Documentation
A [Docs Page](https://opensourcekingdom.github.io/OSK.Petra.Acquisitions/index.html) is available to help with code search

# Contributions and Issues
Any and all contributions are appreciated! Please be sure to follow the branch naming convention OSK-{issue number}-{deliminated}-{branch}-{name} as current workflows rely on it for automatic issue closure. Please submit issues for discussion and tracking using the github issue tracker.
