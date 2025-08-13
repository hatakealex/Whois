using System;
using System.Collections;
using System.Net;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;
using Whois.Core;
using Whois.NET;

namespace Whois
{
    public partial class Form1 : Form
    {
        readonly string safeCountry = "RU"; // Важно - заглавными
        Hashtable ips;
        bool taskEnabled = false;

        public Form1()
        {
            InitializeComponent();
            tabPage2.Text = safeCountry;
        }

        #region WHOIS

        private void IPCheck(string ip, string count)
        {
            InvokeIfNeeded(() => {
                progressBar1.Value = progressBar1.Value + 1;
            });

            if (!IPAddress.TryParse(ip, out _))
            {
                InvokeIfNeeded(() => {
                    MessageBox.Show($"{ip} - Неверный формат IP-адреса");
                });
                
                return;
            }

            try
            {
                var response = WhoisClient.Query(ip);
                string country = GetCountryFromResponse(response);
                string cidr = GetCidrFromResponse(response);

                InvokeIfNeeded(() =>
                {
                    if (country != null && country.ToUpper().Contains(safeCountry))
                        textBox_safe.Text = $"{textBox_safe.Text}{ip}\t {country}\t Встречается {count}\t CIDR: {cidr}\r\n\r\n";
                    else
                        textBox_other.Text = $"{textBox_other.Text}{ip}\t {country}\t Встречается {count}\t CIDR: {cidr}\r\n\r\n";
                });
                
            }
            catch (Exception ex)
            {
                InvokeIfNeeded(() => {
                    MessageBox.Show($"{ip} - Ошибка: {ex.Message}");
                });
            }
        }

        private static string GetCountryFromResponse(WhoisResponse response)
        {
            // Поиск страны в стандартных полях
            var countryMatch = Regex.Match(response.Raw, @"(?i)(country|countrycode):\s*(\w+)");
            return countryMatch.Success
                ? countryMatch.Groups[2].Value.Trim().ToUpper()
                : "??";
        }

        private static string GetCidrFromResponse(WhoisResponse response)
        {
            // Собираем все CIDR блоки в этот список
            var allCidrs = new System.Collections.Generic.HashSet<string>();

            // 1. Ищем явные CIDR блоки (может быть несколько записей или несколько блоков в одной записи)
            var cidrMatches = Regex.Matches(response.Raw, @"(?i)(route|cidr):\s*([0-9./,\s]+)");
            foreach (Match match in cidrMatches)
            {
                var cidrValues = match.Groups[2].Value.Split(new[] { ',', ' ', '\t', '\n', '\r' },
                                                            StringSplitOptions.RemoveEmptyEntries);
                foreach (var cidr in cidrValues)
                {
                    if (IsValidCidr(cidr.Trim()))
                        allCidrs.Add(cidr.Trim());
                }
            }

            // 2. Если CIDR не найден, ищем inetnum/netrange (может быть несколько)
            if (allCidrs.Count == 0)
            {
                var rangeMatches = Regex.Matches(
                    response.Raw,
                    @"(?i)(inetnum|netrange):\s*([0-9.]+)\s*-\s*([0-9.]+)"
                );

                foreach (Match match in rangeMatches)
                {
                    try
                    {
                        uint startIp = IpToUint(match.Groups[2].Value.Trim());
                        uint endIp = IpToUint(match.Groups[3].Value.Trim());
                        var cidr = ConvertRangeToCidr(startIp, endIp);
                        if (IsValidCidr(cidr))
                            allCidrs.Add(cidr);
                    }
                    catch
                    {
                        // Если не удалось преобразовать в CIDR, добавляем как диапазон
                        allCidrs.Add($"{match.Groups[2].Value.Trim()} - {match.Groups[3].Value.Trim()}");
                    }
                }
            }

            return allCidrs.Count > 0 ? string.Join(", ", allCidrs) : "не найден";
        }

        // Проверка валидности CIDR формата
        private static bool IsValidCidr(string cidr)
        {
            if (string.IsNullOrWhiteSpace(cidr)) return false;

            // Проверяем формат x.x.x.x/y
            var parts = cidr.Split('/');
            if (parts.Length != 2) return false;

            if (!IPAddress.TryParse(parts[0], out _)) return false;
            if (!int.TryParse(parts[1], out int prefix)) return false;

            return prefix >= 0 && prefix <= 32;
        }

        private static uint IpToUint(string ip)
        {
            var address = IPAddress.Parse(ip);
            var bytes = address.GetAddressBytes();
            return ((uint)bytes[0] << 24) | ((uint)bytes[1] << 16) | ((uint)bytes[2] << 8) | bytes[3];
        }

        private static string ConvertRangeToCidr(uint startIp, uint endIp)
        {
            uint range = endIp - startIp + 1;
            uint mask = ~(range - 1);
            int prefix = 32;

            // Проверяем, является ли диапазон валидным CIDR-блоком
            if (((mask ^ (mask - 1)) == (mask << 1) - 1) &&
                (startIp & mask) == startIp)
            {
                while ((mask & 1) == 0)
                {
                    mask >>= 1;
                    prefix--;
                }
                return $"{UintToIp(startIp)}/{prefix}";
            }

            // Возвращаем исходный диапазон, если не получилось преобразовать
            return $"{UintToIp(startIp)} - {UintToIp(endIp)}";
        }

        private static string UintToIp(uint ip)
        {
            return $"{(ip >> 24)}.{((ip >> 16) & 0xFF)}.{((ip >> 8) & 0xFF)}.{ip & 0xFF}";
        }

        private async Task infLoop()
        {
            await Task.Run(Print);                // выполняется асинхронно
        }

        private void Print()
        {
            
            string log_patch = openFileDialog1.FileName;

            ips = IpParser.ParseLog(log_patch);

            if (ips == null || ips.Count == 0)
                return;

            InvokeIfNeeded(() => {
                progressBar1.Value = 0;
                progressBar1.Maximum = ips.Count;
                textBox_other.Clear();
                textBox_safe.Clear();
            });

            foreach (DictionaryEntry ip in ips)
            {
                IPCheck($"{ip.Key}", $"{ip.Value}");
            }
            
        }

        #endregion

        public void InvokeIfNeeded(Action action)
        {
            if (InvokeRequired)
                BeginInvoke(action);
            else
                action.Invoke();
        }

        private async void button1_Click(object sender, EventArgs e)
        {
            if (taskEnabled)
            {
                MessageBox.Show("Дождитесь окончания операции", "Задача уже запущена");
                return;
            }
            taskEnabled = true;
            if (openFileDialog1.ShowDialog() == DialogResult.OK)
            {
                await infLoop();
            }
            taskEnabled = false;

            progressBar1.Value = 0;
        }
    }
}
