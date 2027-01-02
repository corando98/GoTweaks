using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Shared.Data;
using Shared.Enums;
using Windows.Foundation.Collections;
using Xunit;

namespace GoTweaks.Tests
{
    public class PropertyTests
    {
        private sealed class TestProperty<T> : GenericProperty<T>
        {
            public int Changes { get; private set; }

            public TestProperty(T initial, Function function = Function.TDP) : base(initial, null, function)
            {
                PropertyChanged += (_, e) => Changes++;
            }

            public bool Apply(T next, long time) => base.SetValue(next, time);
            protected override Task<object> SendMessageAsync(ValueSet request) => null;
        }

        [Fact]
        public void AutomaticDefaultChangesAndResyncDoNotRaiseUserChoices()
        {
            var enabled = new TestProperty<bool>(true, Function.DefaultGameProfileEnabled);
            XboxGamingBarHelper.DefaultGameProfiles.DefaultGameProfileRules.PublishEnabled(enabled, false);
            XboxGamingBarHelper.DefaultGameProfiles.DefaultGameProfileRules.PublishEnabled(enabled, false);
            Assert.False(enabled.Value);
            Assert.Equal(0, enabled.Changes);
            enabled.SetValueNow(true);
            Assert.Equal(1, enabled.Changes);
        }

        [Fact]
        public void EqualValueAdvancesTimestampWithoutNotifyingAndBlocksOlderUpdates()
        {
            var property = new TestProperty<int>(10);
            Assert.True(property.Apply(10, 20));
            Assert.Equal(20, property.UpdatedTime);
            Assert.False(property.Apply(12, 19));
            Assert.False(property.Apply(10, 18));
            Assert.Equal(20, property.UpdatedTime);
            Assert.Equal(10, property.Value);
            Assert.Equal(0, property.Changes);

            Assert.True(property.Apply(12, 20));
            Assert.Equal(12, property.Value);
            Assert.Equal(1, property.Changes);
        }

        [Fact]
        public void UntimestampedSnapshotOnlyInitializesAnUnstampedProperty()
        {
            var property = new TestProperty<int>(0);
            Assert.True(property.Apply(15, 0));
            long time = property.UpdatedTime;
            Assert.True(time > 0);
            Assert.False(property.Apply(0, 0));
            Assert.Equal(time, property.UpdatedTime);
            Assert.Equal(15, property.Value);
            Assert.Equal(1, property.Changes);
        }

        [Fact]
        public void ProfileValuesReplaceAnEarlierUserChange()
        {
            var property = new TestProperty<int>(3);
            property.Apply(255, DateTime.Now.AddSeconds(1).Ticks);
            Assert.False(property.SetValue((object)3));
            Assert.True(property.SetValueNow(3));
            Assert.Equal(3, property.Value);
            Assert.Equal(2, property.Changes);
        }

        [Fact]
        public void ChangesStillApplyAfterTheClockIsSetBack()
        {
            var property = new TestProperty<int>(10);
            property.Apply(20, DateTime.Now.AddHours(1).Ticks);
            Assert.True(property.Apply(25, DateTime.Now.Ticks));
            Assert.Equal(25, property.Value);
            Assert.False(property.Apply(30, DateTime.Now.AddMinutes(-1).Ticks));

            // A profile switch stamps one second ahead so that messages already on their way lose.
            property.Apply(28, DateTime.Now.AddSeconds(1).Ticks);
            Assert.False(property.Apply(12, DateTime.Now.Ticks));
        }

        [Fact]
        public void PipeSetWithoutTimestampCannotOverwriteAuthoritativeValue()
        {
            var property = new TestProperty<int>(0);
            property.Apply(15, 10);
            new FunctionalProperties(property).HandlePipeMessage(new ValueSet
            {
                { "Function", (int)Function.TDP }, { "Command", (int)Command.Set }, { "Content", "0" }
            });
            Assert.Equal(15, property.Value);
            Assert.Equal(10, property.UpdatedTime);
        }

        [Fact]
        public void RemoteZeroOnlyInitializesWhileLocalZeroRemainsAWrite()
        {
            var property = new TestProperty<int>(0);
            Assert.True(property.ApplySnapshot("12", 0));
            long time = property.UpdatedTime;
            Assert.False(property.ApplySnapshot("13", 0));
            Assert.False(property.ApplySnapshot("14", time - 1));
            Assert.True(property.ApplySnapshot("15", time));
            Assert.True(property.SetValue((object)16, 0));
            Assert.Equal(16, property.Value);
            Assert.Equal(3, property.Changes);
        }

        [Fact]
        public void AfterReconnectUnstampedSnapshotReplacesValuesFromTheOldHelper()
        {
            var property = new TestProperty<int>(0);
            property.Apply(15, 100);
            try
            {
                FunctionalProperty.ConnectionStart = 200; // helper restarted
                Assert.True(property.ApplySnapshot("30", 0));
                Assert.Equal(30, property.Value);
                // Now stamped within this connection, so a late unstamped reply loses.
                Assert.False(property.ApplySnapshot("15", 0));
                Assert.Equal(30, property.Value);
            }
            finally { FunctionalProperty.ConnectionStart = 0; }
        }

        [Fact]
        public void ListEqualityUsesOrderedContents()
        {
            var ints = new TestProperty<List<int>>(new List<int> { 1, 2 });
            Assert.True(ints.Apply(new List<int> { 1, 2 }, 20));
            Assert.Equal(0, ints.Changes);
            Assert.Equal(20, ints.UpdatedTime);
            Assert.True(ints.Apply(new List<int> { 2, 1 }, 21));
            Assert.Equal(1, ints.Changes);

            var names = new TestProperty<List<string>>(new List<string> { "one" });
            Assert.True(names.Apply(new List<string> { "one" }, 20));
            Assert.Equal(0, names.Changes);
            Assert.True(names.Apply(new List<string> { "one", "two" }, 21));
            Assert.Equal(1, names.Changes);
        }

        [Fact]
        public void ForceReplacesFieldsIgnoredByEqualityAndAlwaysNotifies()
        {
            var game = new RunningGame(42, "Game", "game.exe", 60, true);
            var property = new TestProperty<RunningGame>(game, Function.RunningGame);
            game.GameId.IconPath = "icon.png";
            Assert.True(property.Apply(game, 10));
            Assert.Null(property.Value.GameId.IconPath);
            Assert.Equal(0, property.Changes);

            Assert.True(property.ForceSetValue(game));
            Assert.Equal("icon.png", property.Value.GameId.IconPath);
            Assert.True(property.UpdatedTime > 10);
            Assert.True(property.ForceSetValue(game));
            Assert.Equal(2, property.Changes);
        }

        [Fact]
        public void RegistrySkipsNullsAndKeepsFirstRegistrationDuringConstructionAndAdd()
        {
            var first = new TestProperty<int>(15);
            var duplicate = new TestProperty<int>(20);
            var boost = new TestProperty<bool>(false, Function.CPUBoost);
            var registry = new FunctionalProperties(null, first, null, duplicate, boost);
            registry.Add(null);
            registry.Add(duplicate);
            var osd = new TestProperty<int>(1, Function.OSD);
            registry.Add(osd);

            Assert.True(registry.TryGetProperty(Function.TDP, out var tdp));
            Assert.Same(first, tdp);
            Assert.True(registry.TryGetProperty(Function.OSD, out var added));
            Assert.Same(osd, added);
            registry.HandlePipeMessage(new ValueSet
            {
                { "Function", (int)Function.CPUBoost }, { "Command", (int)Command.Set },
                { "Content", "True" }, { "UpdatedTime", 55L }
            });
            Assert.True(boost.Value);
            Assert.False(boost.SuppressRemoteSync);
            var response = registry.HandlePipeMessage(new ValueSet
            {
                { "Function", (int)Function.CPUBoost }, { "Command", (int)Command.Get }
            });
            Assert.Equal(true, response["Content"]);
            Assert.Equal(55L, response["UpdatedTime"]);
        }

        [Theory]
        [InlineData(Function.None)]
        [InlineData((Function)int.MaxValue)]
        public void UnknownFunctionGetsAnErrorResponse(Function function)
        {
            var registry = new FunctionalProperties(new TestProperty<int>(15));
            Assert.False(registry.TryGetProperty(function, out var missing));
            Assert.Null(missing);
            var response = registry.HandlePipeMessage(new ValueSet
            {
                { "Function", (int)function }, { "Command", (int)Command.Get }
            });
            Assert.Equal((int)Command.Response, response["Command"]);
            Assert.Equal((int)function, response["Function"]);
            Assert.NotEmpty(Assert.IsType<string>(response["Error"]));
        }
    }
}
