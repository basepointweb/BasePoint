using BasePoint.Core.Domain.Entities;
using BasePoint.Core.Domain.Entities.Interfaces;
using BasePoint.Core.Domain.Enumerators;
using BasePoint.Core.Domain.Interceptors;
using FluentAssertions;
using System.Collections;
using Xunit;

namespace BasePoint.Core.Tests.Domain.Entities
{
    public class EntityListChangeTrackingTests
    {
        public class TrackedItem : BaseEntity
        {
            public virtual string Name { get; set; }
        }

        public class TrackedParent : BaseEntity
        {
            public virtual IEntityList<TrackedItem> Items { get; protected set; }

            public TrackedParent()
            {
                Items = new EntityList<TrackedItem>(this);
            }
        }

        private static TrackedParent CreateLoadedParent(params string[] names)
        {
            var parent = new TrackedParent();

            foreach (var name in names)
                parent.Items.Add(new TrackedItem { Name = name });

            parent.SetStateAsUnchanged();

            return parent;
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void RemoveWhere_ListHasItemsToRemove_RemovesThemAndRecordsDeletions(bool whereIn)
        {
            var parent = CreateLoadedParent("A", "B", "C");

            var removed = whereIn
                ? parent.Items.RemoveWhereIn(x => x.Name, ["A", "B"])
                : parent.Items.RemoveWhereNotIn(x => x.Name, ["C"]);

            removed.Select(x => x.Name).Should().Equal("A", "B");
            parent.Items.Select(x => x.Name).Should().Equal("C");
            parent.Items.DeletedItems.Should().HaveCount(2).And.OnlyContain(x => x.State == EntityState.Deleted);
            parent.State.Should().Be(EntityState.Updated);
        }

        [Fact]
        public void Equalize_ListsDiffer_RemovesUpdatesAndAddsItems()
        {
            var parent = CreateLoadedParent("A", "B");
            var removedItem = parent.Items[0];
            var keptItem = parent.Items[1];

            var changedItem = new TrackedItem { Name = "B2" };
            typeof(BaseEntity).GetProperty(nameof(BaseEntity.Id)).SetValue(changedItem, keptItem.Id);
            var newItem = new TrackedItem { Name = "C" };

            parent.Items.Equalize([changedItem, newItem]);

            parent.Items.Select(x => x.Name).Should().Equal("B2", "C");
            parent.Items.DeletedItems.Should().ContainSingle().Which.Should().BeSameAs(removedItem);
            keptItem.State.Should().Be(EntityState.Updated);
            newItem.State.Should().Be(EntityState.New);
            parent.State.Should().Be(EntityState.Updated);
        }

        [Fact]
        public void Equalize_ProxiedItem_MarksItAsUpdated()
        {
            var parent = new EntityStateControlInterceptor(CreateLoadedParent("A")).CreateEntityWihStateControl(CreateLoadedParent("A"));
            var changedItem = new TrackedItem { Name = "A2" };
            typeof(BaseEntity).GetProperty(nameof(BaseEntity.Id)).SetValue(changedItem, parent.Items[0].Id);

            parent.Items.Equalize([changedItem]);

            parent.Items[0].State.Should().Be(EntityState.Updated);
            parent.Items[0].GetPropertiesToPersist().Should().ContainKey(nameof(TrackedItem.Name));
        }

        [Theory]
        [InlineData("Insert")]
        [InlineData("InsertObject")]
        [InlineData("ItemsAdd")]
        [InlineData("ItemsInsert")]
        public void AddingByAnyMember_LoadedParent_MarksParentAsUpdated(string member)
        {
            var parent = CreateLoadedParent("A");
            var item = new TrackedItem { Name = "B" };

            switch (member)
            {
                case "Insert": parent.Items.Insert(0, item); break;
                case "InsertObject": ((IList)parent.Items).Insert(0, item); break;
                case "ItemsAdd": parent.Items.Items.Add(item); break;
                case "ItemsInsert": parent.Items.Items.Insert(0, item); break;
            }

            parent.Items.Should().HaveCount(2);
            parent.State.Should().Be(EntityState.Updated);
        }

        [Theory]
        [InlineData("Clear")]
        [InlineData("ItemsClear")]
        [InlineData("ItemsRemove")]
        [InlineData("ItemsRemoveAt")]
        [InlineData("Replace")]
        [InlineData("ItemsReplace")]
        public void RemovingByAnyMember_LoadedItem_RecordsDeletionAndMarksParent(string member)
        {
            var parent = CreateLoadedParent("A");
            var item = parent.Items[0];

            switch (member)
            {
                case "Clear": parent.Items.Clear(); break;
                case "ItemsClear": parent.Items.Items.Clear(); break;
                case "ItemsRemove": parent.Items.Items.Remove(item); break;
                case "ItemsRemoveAt": parent.Items.Items.RemoveAt(0); break;
                case "Replace": parent.Items[0] = new TrackedItem(); break;
                case "ItemsReplace": parent.Items.Items[0] = new TrackedItem(); break;
            }

            parent.Items.DeletedItems.Should().ContainSingle().Which.Should().BeSameAs(item);
            item.State.Should().Be(EntityState.Deleted);
            parent.State.Should().Be(EntityState.Updated);
        }

        [Fact]
        public void Clear_EmptyList_DoesNotMarkParent()
        {
            var parent = CreateLoadedParent();

            parent.Items.Clear();

            parent.State.Should().Be(EntityState.Unchanged);
        }

        [Fact]
        public void Remove_EqualInstance_DeletesTheOneInTheList()
        {
            var parent = CreateLoadedParent("A");
            var storedItem = parent.Items[0];
            var sameItem = new TrackedItem();
            typeof(BaseEntity).GetProperty(nameof(BaseEntity.Id)).SetValue(sameItem, storedItem.Id);

            parent.Items.Remove(sameItem);

            parent.Items.DeletedItems.Should().ContainSingle().Which.Should().BeSameAs(storedItem);
        }

        [Fact]
        public void CreateEntityWihStateControl_EntityWithItems_DoesNotChangeStates()
        {
            var loaded = CreateLoadedParent("A", "B");

            var parent = new EntityStateControlInterceptor(loaded).CreateEntityWihStateControl(loaded);

            parent.State.Should().Be(EntityState.Unchanged);
            parent.Items.Should().HaveCount(2).And.OnlyContain(x => x.State == EntityState.Unchanged);
            parent.Items.DeletedItems.Should().BeEmpty();
        }
    }
}
