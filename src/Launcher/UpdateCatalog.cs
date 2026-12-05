using System;
using System.Collections.Generic;
using System.Net;
using System.Web.Script.Serialization;

namespace LegaiaReborn
{
    static class UpdateCatalog
    {
        const string Repo = "BrutusBossNL/LegaiaReborn";
        const string Api = "https://api.github.com/repos/" + Repo;
        const string Site = "https://github.com/" + Repo;

        public static string FindPackage(string channel)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            using (var client = new WebClient())
            {
                client.Headers[HttpRequestHeader.UserAgent] = "LegaiaReborn";
                client.Headers[HttpRequestHeader.Accept] = "application/vnd.github+json";
                var json = new JavaScriptSerializer();
                if (channel == "Experimental")
                {
                    var result = json.Deserialize<Dictionary<string, object>>(client.DownloadString(
                        Api + "/actions/artifacts?name=LegaiaReborn-Experimental&per_page=25"));
                    foreach (var item in (System.Collections.IEnumerable)result["artifacts"])
                    {
                        var artifact = (Dictionary<string, object>)item;
                        if ((bool)artifact["expired"]) continue;
                        object workflow;
                        if (!artifact.TryGetValue("workflow_run", out workflow) || workflow == null) continue;
                        var run = (Dictionary<string, object>)workflow;
                        return Site + "/actions/runs/" + Convert.ToInt64(run["id"]);
                    }
                    return null;
                }
                bool preview = channel == "Preview";
                var releases = json.Deserialize<Dictionary<string, object>[]>(client.DownloadString(Api + "/releases?per_page=50"));
                foreach (var release in releases)
                {
                    var tag = (string)release["tag_name"];
                    if ((bool)release["draft"] || (bool)release["prerelease"] != preview ||
                        tag.IndexOf("experimental", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                    foreach (var item in (System.Collections.IEnumerable)release["assets"])
                    {
                        var asset = (Dictionary<string, object>)item;
                        string name = (string)asset["name"];
                        if (String.Equals(name, "LegaiaReborn-Installer.exe", StringComparison.OrdinalIgnoreCase) ||
                            String.Equals(name, "LegaiaReborn-windows-x64.zip", StringComparison.OrdinalIgnoreCase))
                            return Site + "/releases/tag/" + Uri.EscapeDataString(tag);
                    }
                }
                return null;
            }
        }
    }
}
