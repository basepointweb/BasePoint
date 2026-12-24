using BasePoint.Core.Application.Cqrs.QueryProviders;
using BasePoint.Core.Application.UseCases;
using BasePoint.Core.Domain.Cqrs;
using BasePoint.Core.Domain.Cqrs.CommandProviders;
using BasePoint.Core.Domain.Entities;
using BasePoint.Core.Domain.Enumerators;
using BasePoint.Core.Domain.Repositories;
using BasePoint.Core.Domain.Repositories.Interfaces;
using BasePoint.Core.Exceptions;
using BasePoint.Core.UnitOfWork;
using BasePoint.Core.UnitOfWork.Interfaces;
using FluentAssertions;
using Moq;
using Xunit;

namespace BasePoint.Core.Tests.Application.UseCases
{
    public class EntityUseCasesTests
    {
        private const string NotFound = "900;Sample {0} does not exist.";

        public class Sample : ActivatableEntity
        {
            public virtual bool Locked { get; set; }

            public override void Inactivate()
            {
                ValidationException.ThrowIf(Locked, "901;Locked.");
                base.Inactivate();
            }
        }

        public class SampleRepository(ICqrsCommandProvider<Sample> provider) : Repository<Sample>(provider) { }

        private class InactivateSample(IRepository<Sample> repository, IUnitOfWork unitOfWork)
            : InactivateUseCase<Sample, bool>(repository, unitOfWork)
        {
            public bool Deny { get; set; }
            public int Saved { get; private set; }
            public int Failed { get; private set; }
            protected override string NotFoundMessage => NotFound;
            protected override Task<bool> CanAccessAsync(Sample entity, Guid input) => Task.FromResult(!Deny);
            protected override Task<bool> ToOutputAsync(Sample entity, Guid input) => Task.FromResult(entity.IsActive);
            protected override Task AfterSavedAsync(Sample entity, Guid input) { Saved++; return Task.CompletedTask; }
            protected override Task AfterSaveFailedAsync(Sample entity, Guid input) { Failed++; return Task.CompletedTask; }
        }

        private class DeleteSample(IRepository<Sample> repository, IUnitOfWork unitOfWork, List<string> calls)
            : DeleteUseCase<Sample>(repository, unitOfWork)
        {
            protected override string NotFoundMessage => NotFound;
            protected override Task OnDeletingAsync(Sample entity, Guid input) { calls.Add("dependents"); return Task.CompletedTask; }
            protected override Task OnDeletingReferencesAsync(Sample entity, Guid input) { calls.Add("references"); return Task.CompletedTask; }
        }

        private class GetSample(ICqrsQueryProvider<string> provider) : GetByIdUseCase<ICqrsQueryProvider<string>, string>(provider)
        {
            protected override string NotFoundMessage => NotFound;
            protected override Task<bool> CanAccessAsync(string output) => Task.FromResult(output != "hidden");
        }

        private class BatchSample(IRepository<Sample> repository, IUnitOfWork unitOfWork, List<Guid> done)
            : BatchUseCase<IList<Guid>, Sample>(repository, unitOfWork)
        {
            protected override string NotFoundMessage => NotFound;
            protected override IEnumerable<Guid> GetIds(IList<Guid> input) => input;
            protected override Task<Func<Task>> ApplyAsync(Sample entity, IList<Guid> input)
            {
                entity.Inactivate();
                return Task.FromResult<Func<Task>>(() => { done.Add(entity.Id); return Task.CompletedTask; });
            }
        }

        private static Sample NewSample(bool locked = false)
        {
            var sample = new Sample { Locked = locked };
            typeof(BaseEntity).GetProperty(nameof(BaseEntity.Id))!.SetValue(sample, Guid.NewGuid());
            return sample;
        }

        private static (SampleRepository Repository, Mock<ICqrsCommandProvider<Sample>> Provider) Loaded(Sample sample)
        {
            var provider = new Mock<ICqrsCommandProvider<Sample>>();
            provider.Setup(x => x.GetById(sample.Id)).ReturnsAsync(sample);
            return (new SampleRepository(provider.Object), provider);
        }

        private static Mock<IUnitOfWork> UnitOfWork(bool success = true)
        {
            var unitOfWork = new Mock<IUnitOfWork>();
            unitOfWork.Setup(x => x.SaveChangesAsync()).ReturnsAsync(new UnitOfWorkResult(success, "x"));
            return unitOfWork;
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task GetByIdOrThrow_UsesGetByIdOfAMock(bool exists)
        {
            var sample = NewSample();
            var repository = new Mock<IRepository<Sample>>();
            repository.Setup(x => x.GetById(sample.Id)).ReturnsAsync(exists ? sample : null);

            var act = () => repository.Object.GetByIdOrThrowAsync(sample.Id, NotFound);

            if (exists)
                (await act()).Should().BeSameAs(sample);
            else
                (await act.Should().ThrowAsync<ResourceNotFoundException>()).Which.Errors[0].Message.Should().Contain(sample.Id.ToString());
        }

        [Fact]
        public async Task Inactivate_LoadedEntity_TracksTheChangeThroughTheProxy()
        {
            var sample = NewSample();
            var (repository, provider) = Loaded(sample);
            var useCase = new InactivateSample(repository, UnitOfWork().Object);

            var output = await useCase.ExecuteAsync(sample.Id);

            output.HasErros.Should().BeFalse();
            output.OutputObject.Should().BeFalse();
            sample.State.Should().Be(EntityState.Updated);
            useCase.Saved.Should().Be(1);
            provider.Verify(x => x.GetUpdateCommand(It.IsAny<Sample>()), Times.Once);
        }

        [Fact]
        public async Task Inactivate_AlreadyInactive_SavesNothing()
        {
            var sample = NewSample();
            sample.Inactivate();
            var unitOfWork = UnitOfWork();
            var useCase = new InactivateSample(Loaded(sample).Repository, unitOfWork.Object);

            var output = await useCase.ExecuteAsync(sample.Id);

            output.HasErros.Should().BeFalse();
            useCase.Saved.Should().Be(0);
            unitOfWork.Verify(x => x.SaveChangesAsync(), Times.Never);
        }

        [Theory]
        [InlineData(true, false, "900")]
        [InlineData(false, true, "901")]
        public async Task Inactivate_DeniedOrRestricted_DoesNotSave(bool deny, bool locked, string code)
        {
            var sample = NewSample(locked);
            var unitOfWork = UnitOfWork();
            var useCase = new InactivateSample(Loaded(sample).Repository, unitOfWork.Object) { Deny = deny };

            var output = await useCase.ExecuteAsync(sample.Id);

            output.Errors.Should().ContainSingle().Which.Code.Should().Be(code);
            sample.IsActive.Should().BeTrue();
            unitOfWork.Verify(x => x.SaveChangesAsync(), Times.Never);
        }

        [Fact]
        public async Task Inactivate_SaveFails_RunsAfterSaveFailed()
        {
            var sample = NewSample();
            var useCase = new InactivateSample(Loaded(sample).Repository, UnitOfWork(success: false).Object);

            var output = await useCase.ExecuteAsync(sample.Id);

            output.HasErros.Should().BeTrue();
            useCase.Failed.Should().Be(1);
            useCase.Saved.Should().Be(0);
        }

        [Fact]
        public async Task Delete_QueuesDependentsEntityAndReferences()
        {
            var sample = NewSample();
            var (repository, provider) = Loaded(sample);
            var calls = new List<string>();
            provider.Setup(x => x.GetDeleteCommand(It.IsAny<Sample>())).Callback(() => calls.Add("entity"));

            var output = await new DeleteSample(repository, UnitOfWork().Object, calls).ExecuteAsync(sample.Id);

            output.OutputObject.Should().BeTrue();
            calls.Should().Equal("dependents", "entity", "references");
        }

        [Fact]
        public async Task Delete_UnknownId_ReturnsNotFound()
        {
            var unitOfWork = UnitOfWork();
            var repository = new Mock<IRepository<Sample>>();

            var output = await new DeleteSample(repository.Object, unitOfWork.Object, []).ExecuteAsync(Guid.NewGuid());

            output.Errors.Should().ContainSingle().Which.Code.Should().Be("900");
            unitOfWork.Verify(x => x.SaveChangesAsync(), Times.Never);
        }

        [Theory]
        [InlineData("record", false)]
        [InlineData("hidden", true)]
        [InlineData(null, true)]
        public async Task GetById_MissingOrDenied_ReturnsNotFound(string record, bool notFound)
        {
            var provider = new Mock<ICqrsQueryProvider<string>>();
            provider.Setup(x => x.GetById(It.IsAny<Guid>())).ReturnsAsync(record);

            var output = await new GetSample(provider.Object).ExecuteAsync(Guid.NewGuid());

            output.HasErros.Should().Be(notFound);
        }

        [Fact]
        public async Task GetAll_ReturnsTheProviderList()
        {
            var provider = new Mock<IListAllCqrsQueryProvider<string>>();
            provider.Setup(x => x.GetAll()).ReturnsAsync(["a"]);

            var output = await new GetAllUseCase<IListAllCqrsQueryProvider<string>, string>(provider.Object).ExecuteAsync(null);

            output.OutputObject.Should().Equal("a");
        }

        [Fact]
        public async Task Batch_SavesWhatSucceededAndReportsTheOthers()
        {
            var ok = NewSample();
            var locked = NewSample(locked: true);
            var missing = Guid.NewGuid();
            var repository = new Mock<IRepository<Sample>>();
            repository.Setup(x => x.FetchByIds(It.IsAny<IEnumerable<Guid>>()))
                .ReturnsAsync([(ok.Id, ok), (locked.Id, locked), (missing, null)]);
            var unitOfWork = UnitOfWork();
            var done = new List<Guid>();

            var output = await new BatchSample(repository.Object, unitOfWork.Object, done).ExecuteAsync([ok.Id, locked.Id, missing]);

            output.OutputObject.Succeeded.Should().Be(1);
            output.OutputObject.Failures.Select(f => f.Id).Should().Equal(locked.Id, missing);
            output.OutputObject.Failures[0].Message.Should().Be("Locked.");
            repository.Verify(x => x.Persist(ok, unitOfWork.Object), Times.Once);
            repository.Verify(x => x.Persist(locked, unitOfWork.Object), Times.Never);
            unitOfWork.Verify(x => x.SaveChangesAsync(), Times.Once);
            done.Should().Equal(ok.Id);
        }

        [Fact]
        public async Task Batch_SaveFails_RunsNoActionAfterSaving()
        {
            var ok = NewSample();
            var repository = new Mock<IRepository<Sample>>();
            repository.Setup(x => x.FetchByIds(It.IsAny<IEnumerable<Guid>>())).ReturnsAsync([(ok.Id, ok)]);
            var done = new List<Guid>();

            var output = await new BatchSample(repository.Object, UnitOfWork(success: false).Object, done).ExecuteAsync([ok.Id]);

            output.HasErros.Should().BeTrue();
            done.Should().BeEmpty();
        }
    }
}
