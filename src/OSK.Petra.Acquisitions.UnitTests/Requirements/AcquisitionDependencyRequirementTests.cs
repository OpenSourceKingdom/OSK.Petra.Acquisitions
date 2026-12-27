using Moq;
using OSK.Petra.Acquisitions.Internal.Models;
using OSK.Petra.Acquisitions.Models;
using OSK.Petra.Acquisitions.Requirements.Dependency;

namespace OSK.Petra.Acquisitions.UnitTests.Requirements;

public class AcquisitionDependencyRequirementTests
{
    #region Variables

    private readonly List<AcquisitionDependency> _dependencies = [];

    private readonly AcquisitionDependencyRequirement _requirement;

    #endregion

    #region Constructors

    public AcquisitionDependencyRequirementTests()
    {
        _requirement = new(_dependencies);
    }

    #endregion

    #region  IsMet

    [Fact]
    public void IsMet_NullContext_ThrowsArgumentNullException()
    {
        // Arrange/Act/Assert
        Assert.Throws<ArgumentNullException>(() => _requirement.IsMet(null!));
    }

    [Fact]
    public void IsMet_NoDependencies_ReturnsTrue()
    {
        // Arrange
        var ownerState = new OwnerAcquisitionState()
        {
            OwnerId = 1
        };
        var context = new AcquisitionRequirementContext(Mock.Of<IAcquirer>(), Guid.NewGuid(), Mock.Of<IAcquireable>(), ownerState, Mock.Of<IServiceProvider>());
        
        // Act/Assert
        Assert.True(_requirement.IsMet(context));
    }

    [Fact]
    public void IsMet_HasDependency_NoAcquisitions_NotSatisfied_ReturnsFalse()
    {
        // Arrange
        var ownerState = new OwnerAcquisitionState()
        {
            OwnerId = 1
        };
        _dependencies.Add(new(Guid.NewGuid(), 1));
        var context = new AcquisitionRequirementContext(Mock.Of<IAcquirer>(), Guid.NewGuid(), Mock.Of<IAcquireable>(), ownerState, Mock.Of<IServiceProvider>());

        // Act/Assert
        Assert.False(_requirement.IsMet(context));
    }


    [Fact]
    public void IsMet_HasDependency_SomeAcquisitions_NotSatisfied_ReturnsFalse()
    {
        // Arrange
        var ownerState = new OwnerAcquisitionState()
        {
            OwnerId = 1
        };
        var acquireableId = Guid.NewGuid();

        ownerState.AcquisitionPathStates.Add(acquireableId, new()
        {
            RootChoiceId = acquireableId,
            ChoiceStates = new()
            {
                {
                    acquireableId,
                    new()
                    {
                        AcquireableId = acquireableId,
                        TotalAcquisitions = 1
                    }
                }
            }
        });

        _dependencies.Add(new(acquireableId, 2));
        var context = new AcquisitionRequirementContext(Mock.Of<IAcquirer>(), Guid.NewGuid(), Mock.Of<IAcquireable>(), ownerState, Mock.Of<IServiceProvider>());

        // Act/Assert
        Assert.False(_requirement.IsMet(context));
    }

    [Fact]
    public void IsMet_HasDependency_Satisfied_ReturnsTrue()
    {
        // Arrange
        var ownerState = new OwnerAcquisitionState()
        {
            OwnerId = 1
        };
        var acquireableId = Guid.NewGuid();

        ownerState.AcquisitionPathStates.Add(acquireableId, new()
        {
            RootChoiceId = acquireableId,
            ChoiceStates = new()
            {
                {
                    acquireableId,
                    new()
                    {
                        AcquireableId = acquireableId,
                        TotalAcquisitions = 1
                    }
                }
            }
        });

        _dependencies.Add(new(acquireableId, 1));
        var context = new AcquisitionRequirementContext(Mock.Of<IAcquirer>(), Guid.NewGuid(), Mock.Of<IAcquireable>(), ownerState, Mock.Of<IServiceProvider>());

        // Act/Assert
        Assert.True(_requirement.IsMet(context));
    }

    [Theory]
    [InlineData(1, 0, true)]
    [InlineData(0, 1, false)]
    public void IsMet_NoPathSpecified_AcquireableInMultiplePaths_UsesPathBeingValidated(long currentPathTotal, long otherPathTotal, bool expected)
    {
        // Arrange
        var ownerState = new OwnerAcquisitionState() { OwnerId = 1 };
        var currentPathId = Guid.NewGuid();
        var acquireableId = Guid.NewGuid();

        ownerState.GetOrAddPathState(Guid.NewGuid()).GetOrCreateState(acquireableId).TotalAcquisitions = otherPathTotal;
        ownerState.GetOrAddPathState(currentPathId).GetOrCreateState(acquireableId).TotalAcquisitions = currentPathTotal;

        _dependencies.Add(new(acquireableId, 1));
        var context = new AcquisitionRequirementContext(Mock.Of<IAcquirer>(), currentPathId, Mock.Of<IAcquireable>(), ownerState, Mock.Of<IServiceProvider>());

        // Act
        var result = _requirement.IsMet(context);

        // Assert
        Assert.Equal(expected, result);
    }

    [Fact]
    public void IsMet_NoPathSpecified_AcquiredWithinAnotherPath_ReturnsTrue()
    {
        // Arrange
        var ownerState = new OwnerAcquisitionState() { OwnerId = 1 };
        var acquireableId = Guid.NewGuid();

        ownerState.GetOrAddPathState(Guid.NewGuid()).GetOrCreateState(acquireableId).TotalAcquisitions = 1;

        _dependencies.Add(new(acquireableId, 1));
        var context = new AcquisitionRequirementContext(Mock.Of<IAcquirer>(), Guid.NewGuid(), Mock.Of<IAcquireable>(), ownerState, Mock.Of<IServiceProvider>());

        // Act
        var result = _requirement.IsMet(context);

        // Assert
        Assert.True(result);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void IsMet_PathSpecified_OnlyUsesSpecifiedPath(bool acquiredInSpecifiedPath)
    {
        // Arrange
        var ownerState = new OwnerAcquisitionState() { OwnerId = 1 };
        var specifiedPathId = Guid.NewGuid();
        var currentPathId = Guid.NewGuid();
        var acquireableId = Guid.NewGuid();

        ownerState.GetOrAddPathState(acquiredInSpecifiedPath ? specifiedPathId : currentPathId).GetOrCreateState(acquireableId).TotalAcquisitions = 1;

        _dependencies.Add(new(specifiedPathId, acquireableId, 1));
        var context = new AcquisitionRequirementContext(Mock.Of<IAcquirer>(), currentPathId, Mock.Of<IAcquireable>(), ownerState, Mock.Of<IServiceProvider>());

        // Act
        var result = _requirement.IsMet(context);

        // Assert
        Assert.Equal(acquiredInSpecifiedPath, result);
    }

    #endregion
}
