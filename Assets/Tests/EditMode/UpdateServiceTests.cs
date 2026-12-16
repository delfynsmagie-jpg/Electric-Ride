using ElectricRide.Core;
using NUnit.Framework;

namespace ElectricRide.Tests
{
    /// <summary>The in-game updater: version numbers and the GitHub releases list.</summary>
    public class UpdateServiceTests
    {
        [Test]
        public void Versions_CompareAsNumbers()
        {
            Assert.Greater(UpdateService.Compare("v0.2.31", "0.2.30"), 0);
            Assert.Greater(UpdateService.Compare("0.2.100", "0.2.99"), 0, "100 is after 99, not before");
            Assert.Less(UpdateService.Compare("0.2.9", "0.2.10"), 0);
            Assert.AreEqual(0, UpdateService.Compare("v0.2.30", "0.2.30"));
            Assert.Greater(UpdateService.Compare("0.3.0", "0.2.99"), 0);
            Assert.AreEqual(0, UpdateService.Compare("nightly", "0.2.30"), "not a version: never offered");
            Assert.IsNull(UpdateService.Parse(""));
        }

        const string Json = @"[
 {""tag_name"":""v0.2.33"",""draft"":true,""html_url"":""https://x/v0.2.33"",""body"":"""",""assets"":[{""name"":""ElectricRide-0.2.33.apk"",""browser_download_url"":""https://x/33.apk"",""size"":1}]},
 {""tag_name"":""v0.2.32"",""draft"":false,""html_url"":""https://x/v0.2.32"",""body"":""Version de test 0.2.32\n\nNouveautés : direction plus fluide, LED\n\nAndroid : …"",
  ""assets"":[{""name"":""ElectricRide-0.2.32.apk"",""browser_download_url"":""https://x/32.apk"",""size"":69206016},{""name"":""ElectricRide-Windows-0.2.32.zip"",""browser_download_url"":""https://x/32.zip"",""size"":5}]},
 {""tag_name"":""v0.2.31"",""draft"":false,""html_url"":""https://x/v0.2.31"",""body"":"""",""assets"":[{""name"":""ElectricRide-0.2.31.apk"",""browser_download_url"":""https://x/31.apk"",""size"":2}]}
]";

        [Test]
        public void Picks_TheNewestPublishedFile_ForThisPlatform()
        {
            var a = UpdateService.Pick(Json, "0.2.30", true);
            Assert.IsNotNull(a);
            Assert.AreEqual("0.2.32", a.version, "the draft is skipped");
            Assert.AreEqual("https://x/32.apk", a.downloadUrl);
            Assert.AreEqual("ElectricRide-0.2.32.apk", a.fileName);
            Assert.AreEqual("66 Mo", a.SizeText);
            Assert.AreEqual("direction plus fluide, LED", a.notes);

            var w = UpdateService.Pick(Json, "0.2.30", false);
            Assert.AreEqual("https://x/32.zip", w.downloadUrl, "Windows takes the zip");

            Assert.IsNull(UpdateService.Pick(Json, "0.2.32", true), "already up to date");
            Assert.IsNull(UpdateService.Pick(Json, "0.2.40", true), "never goes back");
            Assert.IsNull(UpdateService.Pick("not json", "0.2.30", true));
            Assert.IsNull(UpdateService.Pick("[]", "0.2.30", true));
        }
    }
}
