using OSK.Petra.Acquisitions.Internal.Models;
using System;
using System.Diagnostics.CodeAnalysis;
using System.Linq;

namespace OSK.Petra.Acquisitions.Models;

/// <summary>
/// A context that provides insights for acquisition requirement validation
/// </summary>
public class AcquisitionRequirementContext
{
    #region Variables

    /// <summary>
    /// The services associated with the acquisition process
    /// </summary>
    public IServiceProvider Services { get; }

    /// <summary>
    /// The acquirer who initiated the acquisition process
    /// </summary>
    public IAcquirer Acquirer { get; }

    /// <summary>
    /// The thing being acquired
    /// </summary>
    public IAcquireable Acquireable { get; }

    private readonly Guid _pathId;
    private readonly OwnerAcquisitionState _state;

    #endregion

    #region Constructors

    internal AcquisitionRequirementContext(IAcquirer acquirer, Guid pathId, IAcquireable acquireable, OwnerAcquisitionState ownerState, IServiceProvider serviceProvider)
    {
        Acquirer = acquirer ?? throw new ArgumentNullException(nameof(acquirer));
        Acquireable = acquireable ?? throw new ArgumentNullException(nameof(acquireable));
        _pathId = pathId;
        _state = ownerState ?? throw new ArgumentNullException(nameof(ownerState));
        Services = serviceProvider ?? throw new ArgumentNullException(nameof(serviceProvider));
    }

    #endregion

    #region Api

    /// <summary>
    /// Attempts to get the progression details for a given acquireable
    /// </summary>
    /// <param name="pathAcquisitionId">The acquisition root path id</param>
    /// <param name="acquireableId">The id for the thing being acquired</param>
    /// <param name="tierProgression">The details if available</param>
    /// <returns>Whether the details exist in the context</returns>
    public bool TryGetChoiceProgression(Guid pathAcquisitionId, Guid acquireableId, [NotNullWhen(true)] out AcquisitionProgressionDetails? tierProgression)
    {
        if (_state.AcquisitionPathStates.TryGetValue(pathAcquisitionId, out var pathState) && pathState.ChoiceStates.TryGetValue(acquireableId, out var choiceState))
        {
            tierProgression = new(acquireableId, choiceState.TotalAcquisitions);
            return true;
        }

        tierProgression = null;
        return false;
    }

    /// <summary>
    /// Attempts to get the progression details for a given acquireable when the path it belongs to is not known
    /// </summary>
    /// <remarks>
    /// 💡Notes:
    /// <list type="bullet">
    /// <item>The path of the choice being validated is used if it contains the acquireable</item>
    /// <item>Otherwise, the path with the most acquisitions of the acquireable is used</item>
    /// </list>
    /// </remarks>
    /// <param name="acquireableId">The id for the thing being acquired</param>
    /// <param name="tierProgression">The details if available</param>
    /// <returns>Whether the details exist in the context</returns>
    public bool TryGetChoiceProgression(Guid acquireableId, [NotNullWhen(true)] out AcquisitionProgressionDetails? tierProgression)
    {
        if (TryGetChoiceProgression(_pathId, acquireableId, out tierProgression))
        {
            return true;
        }

        var choiceStates = _state.AcquisitionPathStates.Values
            .Where(pathState => pathState.ChoiceStates.ContainsKey(acquireableId))
            .Select(pathState => pathState.ChoiceStates[acquireableId])
            .ToArray();
        if (choiceStates.Length is 0)
        {
            return false;
        }

        tierProgression = new(acquireableId, choiceStates.Max(choiceState => choiceState.TotalAcquisitions));
        return true;
    }

    #endregion
}
