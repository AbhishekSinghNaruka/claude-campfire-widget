using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace Campfire.Tests
{
    /// <summary>The two firewall scripts. They are only ever run with -WhatIf, so no rule is touched.</summary>
    public static class F19FirewallScriptsTests
    {
        const string Name = "Claude Campfire: no internet";

        static string Script(string which)
        {
            string root = Path.GetFullPath(Path.Combine(TestRunner.SamplesFolder, @"..\.."));
            return Path.Combine(root, "tools", which + "-firewall-rule.ps1");
        }

        static string PowerShell(string arguments, string folder, out int exit)
        {
            var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe"),
                "-NoProfile -NonInteractive -ExecutionPolicy Bypass " + arguments);
            start.UseShellExecute = false;
            start.CreateNoWindow = true;
            start.RedirectStandardOutput = true;
            start.WorkingDirectory = folder;
            using (Process p = Process.Start(start))
            {
                string text = p.StandardOutput.ReadToEnd();
                p.WaitForExit();
                exit = p.ExitCode;
                return text;
            }
        }

        static string RuleCount()
        {
            int exit;
            return PowerShell("-Command \"@(Get-NetFirewallRule -DisplayName '" + Name + "' -ErrorAction SilentlyContinue).Count\"",
                Path.GetTempPath(), out exit).Trim();
        }

        public static void ScriptsParse()
        {
            var command = new StringBuilder("-Command \"$e = $null; foreach ($f in ");
            command.AppendFormat("'{0}','{1}'", Script("add").Replace("'", "''"), Script("remove").Replace("'", "''"));
            command.Append(") { [void][Management.Automation.Language.Parser]::ParseFile($f, [ref]$null, [ref]$e); $e.Count }\"");
            int exit;
            string text = PowerShell(command.ToString(), Path.GetTempPath(), out exit);
            Check.Equal("0 0", Regex.Replace(text, @"\s+", " ").Trim(), "parse errors in add and remove");
        }

        public static void ScriptsOnlyTouchTheNamedRule()
        {
            foreach (string which in new[] { "add", "remove" })
            {
                string text = File.ReadAllText(Script(which));
                Check.True(!Regex.IsMatch(text, @"[^\x00-\x7F]"), which + " is not ASCII");
                Check.True(text.Contains("$name = '" + Name + "'"), which + " has another rule name");
                Check.Equal(1, Regex.Matches(text, @"\$name\s*=").Count, which + " times the name is set");
                Check.True(!Regex.IsMatch(text, "netsh|Set-ExecutionPolicy|HNetCfg", RegexOptions.IgnoreCase), which + " uses another way in");
                foreach (Match m in Regex.Matches(text, @"\b(\w+-Net\w+)([^\r\n]*)"))
                {
                    string cmdlet = m.Groups[1].Value;
                    if (cmdlet == "Get-NetFirewallApplicationFilter") continue;
                    Check.True(cmdlet == "Get-NetFirewallRule" || cmdlet == "Remove-NetFirewallRule"
                        || (which == "add" && cmdlet == "New-NetFirewallRule"), which + " uses " + cmdlet);
                    Check.True(m.Groups[2].Value.StartsWith(" -DisplayName $name"), which + ": " + cmdlet + " without the exact name");
                }
            }
        }

        public static void WhatIfShowsAndChangesNothing()
        {
            // Spaces, an apostrophe and a letter outside ASCII, given as a relative path.
            string folder = Path.Combine(Path.GetTempPath(), "F19 test " + Guid.NewGuid().ToString("N"));
            string program = Path.Combine(folder, "Ren\u00e9's apps", "fake widget.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(program));
            try
            {
                File.WriteAllBytes(program, new byte[0]);
                string before = RuleCount();
                int exit;
                string text = PowerShell("-File \"" + Script("add") + "\" -WhatIf -Program \"Ren\u00e9's apps\\fake widget.exe\"", folder, out exit);
                Check.Equal(0, exit, "add -WhatIf exit code");
                Check.True(text.Contains("What if:") && text.Contains(Name), "add -WhatIf does not name the rule: " + text);
                Check.True(text.Contains("s apps\\fake widget.exe") && text.Contains(Path.GetFileName(folder) + "\\Ren"),
                    "add -WhatIf does not show the full path: " + text);

                text = PowerShell("-File \"" + Script("add") + "\" -WhatIf -Program \"not there.exe\"", folder, out exit);
                Check.Equal(1, exit, "exit code for a missing program");
                Check.True(text.Contains("Nothing was changed") && !text.Contains("What if:"), "missing program: " + text);

                PowerShell("-File \"" + Script("remove") + "\" -WhatIf", folder, out exit);
                Check.Equal(0, exit, "remove -WhatIf exit code");
                Check.Equal(before, RuleCount(), "number of rules after -WhatIf");
            }
            finally { Directory.Delete(folder, true); }
        }
    }
}
