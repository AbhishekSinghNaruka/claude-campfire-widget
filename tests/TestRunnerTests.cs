using System;

namespace Campfire.Tests
{
    public static class TestRunnerTests
    {
        public static void CheckReportsADifference()
        {
            bool threw = false;
            try { Check.Equal(1, 2, "numbers"); }
            catch (Exception) { threw = true; }
            Check.True(threw, "Check.Equal must fail when the values differ");
        }

        public static void SamplesFolderExists()
        {
            Check.True(System.IO.Directory.Exists(TestRunner.SamplesFolder), "samples folder is missing");
        }
    }
}
