using BasePoint.Core.Domain.Cqrs;
using BasePoint.Core.Domain.Cqrs.CommandProviders;
using BasePoint.Core.Domain.Enumerators;
using BasePoint.Core.Domain.Entities;
using BasePoint.Core.Domain.Entities.Interfaces;
using BasePoint.Core.Domain.Repositories;
using BasePoint.Core.UnitOfWork.Interfaces;
using Moq;
using Xunit;

namespace BasePoint.Core.Tests.Domain.Repositories
{
    public class RepositoryTests
    {
        public class ChildClassTest : BaseEntity
        {
        }

        public class ChildRepositoryTest(ICqrsCommandProvider<IBaseEntity> commandProvider) : Repository<IBaseEntity>(commandProvider)
        {
            public IList<IBaseEntity> Handle(IEnumerable<IBaseEntity> entities) => HandleAfterGetListFromCommandProvider(entities);
        }

        private readonly ChildRepositoryTest _repository;
        private readonly Mock<ICqrsCommandProvider<IBaseEntity>> _commandProvider;
        private readonly Mock<IUnitOfWork> _unitOfWork;
        private readonly Mock<IBaseEntity> _entity;

        public RepositoryTests()
        {
            _commandProvider = new Mock<ICqrsCommandProvider<IBaseEntity>>();
            _unitOfWork = new Mock<IUnitOfWork>();
            _entity = new Mock<IBaseEntity>();

            _repository = new ChildRepositoryTest(_commandProvider.Object);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task ExistsAsync_Always_ReturnsTheAnswerOfTheProvider(bool exists)
        {
            //Arrange
            var exceptId = Guid.NewGuid();
            _commandProvider.Setup(c => c.ExistsAsync("Name", "value", exceptId))
                .ReturnsAsync(exists);

            //Act
            var result = await _repository.ExistsAsync("Name", "value", exceptId);

            //Assert
            Assert.Equal(exists, result);
        }

        [Fact]
        public async Task GetById_Always_StateSetAsUnChanged()
        {
            //Arrange
            _commandProvider.Setup(c => c.GetById(It.IsAny<Guid>()))
                .ReturnsAsync(_entity.Object);

            //Act
            await _repository.GetById(It.IsAny<Guid>());

            //Assert
            _entity.Verify(e => e.SetStateAsUnchanged(), Times.Once);
        }

        [Fact]
        public async Task GetById_EntityDoesNotExists_ReturnsNull()
        {
            //Arrange
            _commandProvider.Setup(c => c.GetById(It.IsAny<Guid>()))
                .ReturnsAsync(null as IBaseEntity);

            //Act
            await _repository.GetById(It.IsAny<Guid>());

            //Assert
            _entity.Verify(e => e.SetStateAsUnchanged(), Times.Never);
        }

        [Fact]
        public void HandleAfterGetListFromCommandProvider_Always_SetsEveryStateAsUnchanged()
        {
            var other = new Mock<IBaseEntity>();

            var result = _repository.Handle([_entity.Object, other.Object]);

            Assert.Equal(2, result.Count);
            _entity.Verify(e => e.SetStateAsUnchanged(), Times.Once);
            other.Verify(e => e.SetStateAsUnchanged(), Times.Once);
        }

        [Fact]
        public void PersistRange_Always_PersistsOnlyTheChangedOnes()
        {
            var unchanged = new Mock<IBaseEntity>();
            unchanged.Setup(e => e.State).Returns(EntityState.Unchanged);
            _entity.Setup(e => e.State).Returns(EntityState.Updated);

            _repository.PersistRange([unchanged.Object, _entity.Object], _unitOfWork.Object);

            _unitOfWork.Verify(c => c.AddComand(It.IsAny<IEntityCommand>()), Times.Once);
            _commandProvider.Verify(c => c.GetUpdateCommand(_entity.Object), Times.Once);
        }

        [Fact]
        public async Task FetchByIds_Always_PairsEachDistinctIdWithItsEntity()
        {
            var id = Guid.NewGuid();
            var missingId = Guid.NewGuid();
            _entity.Setup(e => e.Id).Returns(id);
            _commandProvider.Setup(c => c.GetByIds(It.IsAny<IEnumerable<Guid>>()))
                .ReturnsAsync([_entity.Object]);

            var result = (await _repository.FetchByIds([missingId, id, id])).ToList();

            Assert.Equal([missingId, id], result.Select(r => r.Id));
            Assert.Null(result[0].Entity);
            Assert.NotNull(result[1].Entity);
            _commandProvider.Verify(c => c.GetByIds(It.IsAny<IEnumerable<Guid>>()), Times.Once);
        }

        [Fact]
        public async Task FetchByIds_NoIds_DoesNotQuery()
        {
            Assert.Empty(await _repository.FetchByIds([]));

            _commandProvider.Verify(c => c.GetByIds(It.IsAny<IEnumerable<Guid>>()), Times.Never);
        }

        [Fact]
        public void Persist_StateIsNew_InvokeCreationOfAddCommand()
        {
            //Arrange
            _entity.Setup(e => e.State).Returns(EntityState.New);

            //Act
            _repository.Persist(_entity.Object, _unitOfWork.Object);

            //Assert
            _unitOfWork.Verify(c => c.AddComand(It.IsAny<IEntityCommand>()), Times.Once);
            _commandProvider.Verify(c => c.GetAddCommand(It.IsAny<IBaseEntity>()), Times.Once);
            _commandProvider.Verify(c => c.GetUpdateCommand(It.IsAny<IBaseEntity>()), Times.Never);
            _commandProvider.Verify(c => c.GetDeleteCommand(It.IsAny<IBaseEntity>()), Times.Never);
        }

        [Fact]
        public void Persist_StateIsUnchanged_InvokeNoMethod()
        {
            //Arrange
            _entity.Setup(e => e.State).Returns(EntityState.Unchanged);

            //Act
            _repository.Persist(_entity.Object, _unitOfWork.Object);

            //Assert
            _unitOfWork.Verify(c => c.AddComand(It.IsAny<IEntityCommand>()), Times.Never);
            _commandProvider.Verify(c => c.GetAddCommand(It.IsAny<IBaseEntity>()), Times.Never);
            _commandProvider.Verify(c => c.GetUpdateCommand(It.IsAny<IBaseEntity>()), Times.Never);
            _commandProvider.Verify(c => c.GetDeleteCommand(It.IsAny<IBaseEntity>()), Times.Never);
        }

        [Fact]
        public void Persist_StateIsUpdated_InvokeCreationOfUpdateCommand()
        {
            //Arrange
            _entity.Setup(e => e.State).Returns(EntityState.Updated);

            //Act
            _repository.Persist(_entity.Object, _unitOfWork.Object);

            //Assert
            _unitOfWork.Verify(c => c.AddComand(It.IsAny<IEntityCommand>()), Times.Once);
            _commandProvider.Verify(c => c.GetAddCommand(It.IsAny<IBaseEntity>()), Times.Never);
            _commandProvider.Verify(c => c.GetUpdateCommand(It.IsAny<IBaseEntity>()), Times.Once);
            _commandProvider.Verify(c => c.GetDeleteCommand(It.IsAny<IBaseEntity>()), Times.Never);
        }

        [Fact]
        public void Persist_StateIsDeleted_InvokeCreationOfDeletedCommand()
        {
            //Arrange
            _entity.Setup(e => e.State).Returns(EntityState.Deleted);

            //Act
            _repository.Persist(_entity.Object, _unitOfWork.Object);

            //Assert
            _unitOfWork.Verify(c => c.AddComand(It.IsAny<IEntityCommand>()), Times.Once);
            _commandProvider.Verify(c => c.GetAddCommand(It.IsAny<IBaseEntity>()), Times.Never);
            _commandProvider.Verify(c => c.GetUpdateCommand(It.IsAny<IBaseEntity>()), Times.Never);
            _commandProvider.Verify(c => c.GetDeleteCommand(It.IsAny<IBaseEntity>()), Times.Once);
        }

        [Fact]
        public void Persist_StateIsPersistedDeleted_InvokeCreationOfDeletedCommand()
        {
            //Arrange
            _entity.Setup(e => e.State).Returns(EntityState.PersistedDeleted);

            //Act
            _repository.Persist(_entity.Object, _unitOfWork.Object);

            //Assert
            _unitOfWork.Verify(c => c.AddComand(It.IsAny<IEntityCommand>()), Times.Once);
            _commandProvider.Verify(c => c.GetAddCommand(It.IsAny<IBaseEntity>()), Times.Never);
            _commandProvider.Verify(c => c.GetUpdateCommand(It.IsAny<IBaseEntity>()), Times.Never);
            _commandProvider.Verify(c => c.GetDeleteCommand(It.IsAny<IBaseEntity>()), Times.Once);
        }
    }
}