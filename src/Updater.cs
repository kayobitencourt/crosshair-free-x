using System;
using System.IO;
using System.Net;
using System.Runtime.Serialization;
using System.Threading;

namespace CrosshairFree
{
    /// <summary>Verifica no GitHub se existe uma versao mais nova (so consulta, nunca baixa sozinho).</summary>
    internal static class Updater
    {
        public const string Repo = "kayobitencourt/crosshair-free-x";
        public const string ReleasesPage = "https://github.com/" + Repo + "/releases/latest";
        private const string Api = "https://api.github.com/repos/" + Repo + "/releases/latest";

        [DataContract]
        private sealed class Release
        {
            [DataMember(Name = "tag_name")] public string Tag = null;
            [DataMember(Name = "html_url")] public string Url = null;
        }

        /// <summary>
        /// Chama done(tag, url) com a versao nova, ou done(null, mensagem/null) quando nao ha versao nova
        /// ou a consulta falhou. Roda fora da thread da interface.
        /// </summary>
        public static void CheckAsync(string current, Action<string, string> done)
        {
            ThreadPool.QueueUserWorkItem(_ =>
            {
                try
                {
                    ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; // TLS 1.2
                    var req = (HttpWebRequest)WebRequest.Create(Api);
                    req.UserAgent = "CrosshairFree/" + current;
                    req.Accept = "application/vnd.github+json";
                    req.Timeout = 8000;
                    Release rel;
                    using (var resp = req.GetResponse())
                    using (var st = resp.GetResponseStream())
                    using (var ms = new MemoryStream())
                    {
                        st.CopyTo(ms);
                        rel = Json.Deserialize<Release>(ms.ToArray());
                    }
                    Version latest, mine;
                    if (rel != null && TryVersion(rel.Tag, out latest) && TryVersion(current, out mine) && latest > mine)
                        done(rel.Tag, string.IsNullOrEmpty(rel.Url) ? ReleasesPage : rel.Url);
                    else
                        done(null, null);
                }
                catch (WebException wex) when ((wex.Response as HttpWebResponse)?.StatusCode == HttpStatusCode.NotFound)
                {
                    done(null, "Ainda não há versões publicadas no GitHub");
                }
                catch
                {
                    done(null, "Não foi possível verificar atualizações agora");
                }
            });
        }

        private static bool TryVersion(string s, out Version v)
        {
            v = null;
            if (string.IsNullOrWhiteSpace(s)) return false;
            s = s.Trim().TrimStart('v', 'V');
            int dash = s.IndexOf('-'); if (dash > 0) s = s.Substring(0, dash);
            if (s.IndexOf('.') < 0) s += ".0";
            return Version.TryParse(s, out v);
        }
    }
}
