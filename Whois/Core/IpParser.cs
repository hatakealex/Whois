using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;

namespace Whois.Core
{
    internal class IpParser
    {
        internal static Hashtable ParseLog(string path)
        {
            return ParseUniqueIPs(path);
        }
        
        private static Hashtable ParseUniqueIPs(string filePath)
        {
            var ipSet = new HashSet<string>();
            var ipRegex = new Regex(@"\b(?:25[0-5]|2[0-4][0-9]|[01]?[0-9][0-9]?\.){3}(?:25[0-5]|2[0-4][0-9]|[01]?[0-9][0-9]?)\b", RegexOptions.Compiled);
            Hashtable myData = new Hashtable();

            using (var reader = new StreamReader(filePath))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    var match = ipRegex.Match(line);
                    if (match.Success)
                    {
                        string ip = match.Value;
                        if (ip.Equals("127.0.0.1") || ip.IndexOf("192.168.") == 0)
                            continue;

                        if (ipSet.Add(ip)) // Добавляем и сразу проверяем уникальность
                        {
                            myData.Add(ip, 1);
                        }
                        else
                        {
                            int i = (int)myData[ip];
                            myData[ip] = ++i;
                        }
                    }
                }
            }

            return myData;
        }
    }
}
