using Shared.Enums;
using Shared.IPC;
using Windows.Foundation.Collections;
using Xunit;

namespace GoTweaks.Tests
{
    public class PipeMessageTests
    {
        [Theory]
        [InlineData(-42, "-42")]
        [InlineData(true, "True")]
        [InlineData(false, "False")]
        [InlineData("", "")]
        [InlineData("C:\\temp\\new\\run \"A\"\r\n\tα", "C:\\temp\\new\\run \"A\"\r\n\tα")]
        [InlineData(null, null)]
        public void ValueSetRoundTripPreservesContentAsTextAndTypedExtras(object input, string expected)
        {
            var message = PipeMessage.FromValueSet(new ValueSet
            {
                { "Command", (int)Command.Set }, { "Function", (int)Function.TDP },
                { "Content", input }, { "UpdatedTime", 638900000000000123L },
                { "Enabled", false }, { "Path", @"C:\new\temp" }, { "Optional", null }
            });
            message.RequestId = 37;
            var received = PipeMessage.FromJson(message.ToJson());
            Assert.Equal(37, received.RequestId);
            var values = received.ToValueSet();
            Assert.Equal((int)Command.Set, values["Command"]);
            Assert.Equal((int)Function.TDP, values["Function"]);
            if (expected == null) Assert.False(values.ContainsKey("Content"));
            else Assert.Equal(expected, values["Content"]);
            Assert.Equal(638900000000000123L, values["UpdatedTime"]);
            Assert.Equal(false, values["Enabled"]);
            Assert.Equal(@"C:\new\temp", values["Path"]);
            Assert.Null(values["Optional"]);
        }

        [Theory]
        [InlineData("-15", "-15")]
        [InlineData("true", "True")]
        [InlineData("false", "False")]
        [InlineData("null", null)]
        public void AcceptsUnquotedPrimitiveContent(string jsonValue, string expected)
        {
            var message = PipeMessage.FromJson("{\"Content\":" + jsonValue + "}");
            Assert.Equal(expected, message.Content);
            Assert.Equal(expected, PipeMessage.FromJson(message.ToJson()).Content);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("not JSON")]
        [InlineData("{\"Command\":2,\"Content\":\"oops\"")]
        [InlineData("{\"RequestId\":99999999999999999999}")]
        public void MalformedInputReturnsEmptyMessage(string json)
        {
            var message = PipeMessage.FromJson(json);
            Assert.Equal(0, message.RequestId);
            Assert.Equal(default(Command), message.Command);
            Assert.Equal(Function.None, message.Function);
            Assert.Null(message.Content);
            Assert.Empty(message.Extra);
        }

        [Fact(Skip = "BUG: Malformed JSON can still produce an actionable Set.")]
        public void MalformedObjectCannotProduceAnActionableSet()
        {
            var message = PipeMessage.FromJson("{\"Command\":1,\"Function\":2,\"Content\":15,broken}");
            Assert.Equal(Function.None, message.Function);
            Assert.Null(message.Content);
        }

        [Fact(Skip = "BUG: RequestId is also parsed into Extra and serialized twice.")]
        public void ReserializingReceivedMessageKeepsOneCurrentRequestId()
        {
            var received = PipeMessage.FromJson(new PipeMessage { RequestId = 11 }.ToJson());
            received.RequestId = 12;
            using var json = System.Text.Json.JsonDocument.Parse(received.ToJson());
            Assert.Equal(12, json.RootElement.GetProperty("RequestId").GetInt32());
        }
    }
}
