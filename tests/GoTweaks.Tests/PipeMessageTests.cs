using System.Globalization;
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

        [Theory]
        [InlineData("15,")]
        [InlineData("15,5")]
        [InlineData("01")]
        [InlineData("1.")]
        [InlineData("1e+")]
        [InlineData("true false")]
        [InlineData("\"bad\\q\"")]
        [InlineData("\"ok\"} {\"ExitHelper\":true")]
        [InlineData("15,\"Function\":99999999999999999999")]
        public void InvalidSuffixDiscardsAllFields(string suffix)
        {
            var json = "{\"RequestId\":7,\"ExitHelper\":true,\"Command\":1,\"Function\":2,\"Content\":" + suffix + "}";
            Assert.False(PipeMessage.TryParse(json, out var parsed));
            Assert.Null(parsed);
            MalformedInputReturnsEmptyMessage(json);
        }

        [Fact]
        public void LegacyUpgradeEnvelopeRequiresACompleteObject()
        {
            const string json = "{\"RequestId\":0,\"Extra\":{\"UpgradeHelper\":\"C:\\\\temp\"}}";
            Assert.Equal(@"C:\temp", PipeMessage.FromJson(json).Extra["UpgradeHelper"]);
            Assert.False(PipeMessage.TryParse(json + "}", out _));
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void GermanCultureKeepsWidgetRequestsAndHelperRepliesInvariant(bool widgetRequest)
        {
            var previous = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("de-DE");
                var values = new ValueSet
                {
                    { "Content", 1.5 }, { "Ratio", -2.25f }, { "Small", 1.5e-12 },
                    { "Invalid", double.NaN }, { "Overflow", float.PositiveInfinity },
                    { "UpdatedTime", 638900000000000123L }
                };
                var json = widgetRequest ? PipeMessage.ValueSetToJson(values, 1) : PipeMessage.FromValueSet(values).ToJson();
                using var document = System.Text.Json.JsonDocument.Parse(json);
                Assert.Equal(widgetRequest ? "1.5" : "\"1.5\"", document.RootElement.GetProperty("Content").GetRawText());
                var received = PipeMessage.FromJson(json).ToValueSet();
                Assert.Equal("1.5", received["Content"]);
                Assert.Equal(-2.25, received["Ratio"]);
                Assert.Equal(1.5e-12, received["Small"]);
                Assert.Null(received["Invalid"]);
                Assert.Null(received["Overflow"]);
                Assert.Equal(638900000000000123L, received["UpdatedTime"]);
            }
            finally
            {
                CultureInfo.CurrentCulture = previous;
            }
        }

        [Fact]
        public void MalformedObjectCannotProduceAnActionableSet()
        {
            var message = PipeMessage.FromJson("{\"Command\":1,\"Function\":2,\"Content\":15,broken}");
            Assert.Equal(Function.None, message.Function);
            Assert.Null(message.Content);
        }

        [Fact]
        public void ReserializingReceivedMessageKeepsOneCurrentRequestId()
        {
            var received = PipeMessage.FromJson(new PipeMessage { RequestId = 11 }.ToJson());
            received.RequestId = 12;
            using var json = System.Text.Json.JsonDocument.Parse(received.ToJson());
            Assert.DoesNotContain("RequestId", received.Extra.Keys);
            Assert.Single(json.RootElement.EnumerateObject(), p => p.Name == "RequestId");
            Assert.Equal(12, json.RootElement.GetProperty("RequestId").GetInt32());
        }
    }
}
