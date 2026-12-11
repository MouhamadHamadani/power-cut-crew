using System.Text;
using NUnit.Framework;
using PowerCutCrew.Net;

namespace PowerCutCrew.Tests.EditMode
{
    public class UploadBreakdownTests
    {
        [Test]
        public void AHostThatSentNothing_WritesValidJson()
        {
            // a solo host sends nothing; the metrics file had a comma before "}" (Prompt 16 part 3, solo run)
            var sb = new StringBuilder("{\n");
            UploadBreakdown.AppendJson(sb, 10.0);
            sb.Append("  \"errors\": 0\n}");
            string json = sb.ToString();
            StringAssert.DoesNotMatch(@",\s*}", json);
            StringAssert.Contains("\"uploadPeakSecond\"", json);
        }
    }
}
