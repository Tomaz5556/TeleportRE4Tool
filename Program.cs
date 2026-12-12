using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace Tptre4
{
    public class Option
    {
        public string Label;
        public byte[] Values;
        public Option(string label, string hex)
        {
            Label = label;
            if (string.IsNullOrWhiteSpace(hex))
            {
                Values = [];
            }
            else
            {
                string[] parts = hex.Split([' '], StringSplitOptions.RemoveEmptyEntries);
                Values = new byte[parts.Length];
                for (int i = 0; i < parts.Length; i++)
                {
                    Values[i] = Convert.ToByte(parts[i], 16);
                }
            }
        }
    }

    public partial class MainForm : Form
    {
        private const long StageNumberAddress = 0x03404B5C;

        private static readonly (string Name, int Offset, int Length, byte Fill)[] AevFields =
        [
            ("One",   -91,  2, 0x01),
            ("FF4",   -88,  4, 0xFF),
            ("FF32",  -76, 32, 0xFF),
            ("One2",  -43,  2, 0x01),
            ("One3",  -40,  2, 0x01),
            ("Zeros",  19, 14, 0x00)
        ];

        private readonly ListBox listBox;
        private readonly TextBox txtAddress;
        private readonly TextBox txtGameName;
        private readonly Button btnTeleport;
        private readonly Button btnCancelar;
        private readonly Label lblStatus;
        private readonly System.Windows.Forms.Timer statusTimer;

        private bool _cenarioNaoFuncionaTeleport;
        private string _ultimoStageLabelLido;
        private long _lastInjectedAddr;
        private byte[][] _origBackups;
        private byte[] _origTeleport;
        
        private static readonly JsonSerializerOptions SerializerOptions = new()
        {
            PropertyNameCaseInsensitive = true
        };

        private static readonly List<Option> OptionsTeleport = LoadOptionsFromJson("options-teleport.json");
        private static readonly List<Option> OptionsBuscaSt1 = LoadOptionsFromJson("options-busca-st1.json");
        private static readonly List<Option> OptionsBuscaSt2 = LoadOptionsFromJson("options-busca-st2.json");
        private static readonly List<Option> OptionsBuscaSt3 = LoadOptionsFromJson("options-busca-st3.json");
        private static readonly List<Option> OptionsBuscaSt4 = LoadOptionsFromJson("options-busca-st4.json");
        private static readonly List<Option> OptionsBuscaSt5 = LoadOptionsFromJson("options-busca-st5.json");

        private static List<Option> LoadOptionsFromJson(string fileName)
        {
            string path = Path.Combine(AppContext.BaseDirectory, "Data", fileName);
            string json = File.ReadAllText(path);
            List<JsonOption> items = JsonSerializer.Deserialize<List<JsonOption>>(json, SerializerOptions);
            List<Option> list = [with(items?.Count ?? 0)];
            if (items != null)
            {
                foreach (JsonOption item in items)
                {
                    list.Add(new Option(item.Label ?? string.Empty, item.Values));
                }
            }
            return list;
        }

        private sealed class JsonOption
        {
            public string Label { get; set; }
            public string Values { get; set; }
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, int dwProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool WriteProcessMemory(IntPtr hProcess, IntPtr lpBaseAddress, byte[] lpBuffer, int nSize, out int lpNumberOfBytesWritten);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool ReadProcessMemory(IntPtr hProcess, IntPtr lpBaseAddress, byte[] lpBuffer, int nSize, out int lpNumberOfBytesRead);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern int VirtualQueryEx(IntPtr hProcess, IntPtr lpAddress, out MEMORY_BASIC_INFORMATION lpBuffer, int dwLength);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr hObject);

        [StructLayout(LayoutKind.Sequential)]
        struct MEMORY_BASIC_INFORMATION
        {
            public IntPtr BaseAddress;
            public IntPtr AllocationBase;
            public uint AllocationProtect;
            public IntPtr RegionSize;
            public uint State;
            public uint Protect;
            public uint Type;
        }

        const uint PROCESS_VM_WRITE = 0x0020;
        const uint PROCESS_VM_OPERATION = 0x0008;
        const uint PROCESS_VM_READ = 0x0010;
        const uint PROCESS_QUERY_INFORMATION = 0x0400;

        public MainForm()
        {
            Text = "Teleport Tool - RE4 2007 - feito por tomazm";
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            Width = 420;
            Height = 560;
            MaximizeBox = false;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            StartPosition = FormStartPosition.CenterScreen;

            listBox = new ListBox
            {
                Dock = DockStyle.Top,
                Height = 420,
                Font = new Font("Consolas", 12),
                BackColor = Color.FromArgb(249, 249, 249),
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = 22
            };
            listBox.DrawItem += (sender, e) =>
            {
                if (e.Index < 0)
                {
                    return;
                }
                    
                e.DrawBackground();
                TextRenderer.DrawText(
                    e.Graphics,
                    listBox.Items[e.Index].ToString(),
                    e.Font,
                    e.Bounds,
                    e.ForeColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                e.DrawFocusRectangle();
            };
            foreach (var o in OptionsTeleport)
                listBox.Items.Add(o.Label);
            Controls.Add(listBox);

            var panel = new Panel
            {
                Dock = DockStyle.Bottom,
                Height = 120,
                Font = new Font("Consolas", 11),
                BackColor = Color.FromArgb(220, 220, 220)
            };
            Controls.Add(panel);

            txtAddress = new TextBox
            {
                Text = "0x00000000",
                Visible = false
            };

            var gameNamePanel = new Panel
            {
                Width = 270,
                Height = 36,
                Top = 5
            };
            panel.Controls.Add(gameNamePanel);

            var lblGameName = new Label
            {
                Text = "Name of Game:",
                Left = 0,
                Top = 10,
                Width = 120
            };
            gameNamePanel.Controls.Add(lblGameName);

            txtGameName = new TextBox
            {
                Text = "game.exe",
                Left = 125,
                Top = 7,
                Width = 145
            };
            gameNamePanel.Controls.Add(txtGameName);

            var buttonPanel = new Panel
            {
                Width = 190,
                Height = 36,
                Top = 40
            };
            panel.Controls.Add(buttonPanel);

            btnTeleport = new Button
            {
                Text = "Teleport",
                Left = 0,
                Top = 6,
                Width = 90,
                Height = 30,
                BackColor = Color.FromArgb(255, 255, 255),
                FlatStyle = FlatStyle.Flat
            };
            btnTeleport.FlatAppearance.BorderColor = Color.Black;
            btnTeleport.FlatAppearance.BorderSize = 1;
            btnTeleport.Click += BtnTeleport_Click;
            buttonPanel.Controls.Add(btnTeleport);

            btnCancelar = new Button
            {
                Text = "Cancelar",
                Left = 100,
                Top = 6,
                Width = 90,
                Height = 30,
                BackColor = Color.FromArgb(255, 255, 255),
                FlatStyle = FlatStyle.Flat
            };
            btnCancelar.FlatAppearance.BorderColor = Color.Black;
            btnCancelar.FlatAppearance.BorderSize = 1;
            btnCancelar.Click += BtnCancelar_Click;
            buttonPanel.Controls.Add(btnCancelar);

            lblStatus = new Label
            {
                Text = "Escolha um cenário e clique em Teleport!",
                Left = 0,
                Top = 80,
                Width = panel.ClientSize.Width,
                Height = 38,
                AutoSize = false,
                Padding = new Padding(8, 0, 8, 0),
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Consolas", 9)
            };
            panel.Controls.Add(lblStatus);

            statusTimer = new System.Windows.Forms.Timer 
            { 
                Interval = 2000
            };
            statusTimer.Tick += (sender, e) =>
            {
                statusTimer.Stop();
                lblStatus.Text = string.Empty;
            };

            panel.Resize += (sender, e) =>
            {
                gameNamePanel.Left = Math.Max(0, (panel.ClientSize.Width - gameNamePanel.Width) / 2);
                buttonPanel.Left = Math.Max(0, (panel.ClientSize.Width - buttonPanel.Width) / 2);
                lblStatus.Width = panel.ClientSize.Width;
            };
            gameNamePanel.Left = Math.Max(0, (panel.ClientSize.Width - gameNamePanel.Width) / 2);
            buttonPanel.Left = Math.Max(0, (panel.ClientSize.Width - buttonPanel.Width) / 2);
        }

        private void ShowStatus(string message)
        {
            statusTimer.Stop();
            lblStatus.Text = message;
            statusTimer.Start();
        }

        private bool TryGetGameProcessId(out int processId)
        {
            processId = 0;
            string executableName = Path.GetFileName(txtGameName.Text.Trim());
            string processName = Path.GetFileNameWithoutExtension(executableName);
            if (string.IsNullOrWhiteSpace(processName))
            {
                ShowStatus("Digite o nome do executável do jogo!");
                return false;
            }

            Process[] processes = Process.GetProcessesByName(processName);
            if (processes.Length == 0)
            {
                ShowStatus(executableName + " não está em execução!");
                return false;
            }
            processId = processes[0].Id;
            return true;
        }

        private async void BtnTeleport_Click(object sender, EventArgs e)
        {
            if (listBox.SelectedIndex < 0)
            {
                ShowStatus("Nenhum cenário foi selecionado!");
                return;
            }
            Option optTeleport = OptionsTeleport[listBox.SelectedIndex];

            if (optTeleport.Values == null || optTeleport.Values.Length == 0)
            {
                return;
            }
                
            if (!TryGetGameProcessId(out int pid))
            {
                return;
            }            
            IntPtr hProc = OpenProcess(PROCESS_VM_READ | PROCESS_VM_WRITE | PROCESS_VM_OPERATION | PROCESS_QUERY_INFORMATION, false, pid);
            if (hProc == IntPtr.Zero)
            {
                ShowStatus("Erro ao abrir. Abra a ferramenta no modo administrador!");
                return;
            }

            // Identificar o número da fase atual para injetar no AEV do cenário
            byte[] stageBuf = new byte[4];
            ReadProcessMemory(hProc, new IntPtr(StageNumberAddress), stageBuf, 4, out _);
            uint stageNum = BitConverter.ToUInt32(stageBuf, 0);
            string stageLabelAtual = stageNum.ToString("X4");

            // Verificar se a fase mudou em relação à última leitura
            bool faseMudou = (_ultimoStageLabelLido == null) || (_ultimoStageLabelLido != stageLabelAtual);
            _ultimoStageLabelLido = stageLabelAtual;

            // Se o cenário não funcionou e a fase não mudou, bloquear teleport
            if (_cenarioNaoFuncionaTeleport && !faseMudou)
            {
                ShowStatus("O cenário não funciona o Teleport! Tente em outro cenário!");
                CloseHandle(hProc);
                return;
            }

            long addrParaTeleport = 0;

            int stageGroup = (int)((stageNum >> 8) & 0xFF);
            List<Option> listaBusca;
            if (stageGroup >= 1 && stageGroup <= 5)
            {
                listaBusca = stageGroup switch
                {
                    1 => OptionsBuscaSt1,
                    2 => OptionsBuscaSt2,
                    3 => OptionsBuscaSt3,
                    4 => OptionsBuscaSt4,
                    5 => OptionsBuscaSt5,
                    _ => OptionsBuscaSt1
                };
            }
            else
            {
                listaBusca = OptionsBuscaSt1;
            }

            // Buscar o cenário atual na lista de busca pelo label
            Option optBusca = listaBusca.FirstOrDefault(o => o.Label.Equals(stageLabelAtual, StringComparison.OrdinalIgnoreCase));
            if (optBusca == null)
            {
                _cenarioNaoFuncionaTeleport = true;
                ShowStatus("O cenário não funciona o Teleport! Tente em outro cenário!");
                CloseHandle(hProc);
                return;
            }

            ShowStatus("Buscando o cenário na memória...");
            lblStatus.Refresh();

            IntPtr foundAddr = await Task.Run(() => SearchPatternDirect(hProc, optBusca.Values));

            if (foundAddr == IntPtr.Zero)
            {
                ShowStatus("Coordenadas do cenário não encontradas na memória! Reinicie a fase e tente novamente!");
                CloseHandle(hProc);
                return;
            }

            // Backup dos valores originais do AEV para serem restaurados quando o teleport for cancelado
            _origBackups = new byte[AevFields.Length][];
            for (int i = 0; i < AevFields.Length; i++)
            {
                _origBackups[i] = new byte[AevFields[i].Length];
            }
            
            _origTeleport = new byte[optBusca.Values.Length];
            ReadProcessMemory(hProc, foundAddr, _origTeleport, optBusca.Values.Length, out _);

            for (int i = 0; i < AevFields.Length; i++)
            {
                ReadProcessMemory(hProc, new IntPtr(foundAddr.ToInt64() + AevFields[i].Offset), _origBackups[i], AevFields[i].Length, out _);
            }
            // Valores para serem injetados no AEV dos cenários
            bool okBusca = WriteProcessMemory(hProc, foundAddr, optBusca.Values, optBusca.Values.Length, out _);

            bool allOk = okBusca;
            for (int i = 0; i < AevFields.Length; i++)
            {
                byte[] fillBuf = new byte[AevFields[i].Length];
                for (int j = 0; j < fillBuf.Length; j++)
                {
                    fillBuf[j] = AevFields[i].Fill;
                }
                allOk &= WriteProcessMemory(hProc, new IntPtr(foundAddr.ToInt64() + AevFields[i].Offset), fillBuf, fillBuf.Length, out _);
            }

            if (allOk)
            {
                _cenarioNaoFuncionaTeleport = false;
                _lastInjectedAddr = foundAddr.ToInt64();
                addrParaTeleport = foundAddr.ToInt64();
                txtAddress.Text = "0x" + foundAddr.ToInt64().ToString("X");
            }
            else
            {
                ShowStatus("Injeção falhou!");
                CloseHandle(hProc);
                return;
            }
            // Injetar os valores do cenário selecionado da lista
            IntPtr addr = new(addrParaTeleport);
            bool ok = WriteProcessMemory(hProc, addr, optTeleport.Values, optTeleport.Values.Length, out _);
            CloseHandle(hProc);

            if (ok)
            {
                ShowStatus("Feito! Teleport para " + optTeleport.Label + " !");
            }
            else
            {
                ShowStatus("Teleport falhou!");
            }
        }

        private void BtnCancelar_Click(object sender, EventArgs e)
        {
            if (listBox.SelectedIndex < 0)
            {
                ShowStatus("Não é possível cancelar o Teleport já que nenhum cenário foi selecionado!");
                return;
            }
            Option optTeleport = OptionsTeleport[listBox.SelectedIndex];
            if (optTeleport.Values == null || optTeleport.Values.Length == 0)
            {
                return;
            }
                
            if (_cenarioNaoFuncionaTeleport || _lastInjectedAddr == 0)
            {
                ShowStatus("Não é possível cancelar o Teleport já que o cenário não funciona o Teleport!");
                return;
            }

            if (!TryGetGameProcessId(out int pid))
            {
                return;
            }
            IntPtr addr;
            try
            {
                addr = new IntPtr(Convert.ToInt64(txtAddress.Text, 16));
            }
            catch
            {
                ShowStatus("Endereço inválido!");
                return;
            }
            IntPtr hProc = OpenProcess(PROCESS_VM_WRITE | PROCESS_VM_OPERATION | PROCESS_QUERY_INFORMATION, false, pid);
            if (hProc == IntPtr.Zero)
            {
                ShowStatus("Erro ao abrir. Abra a ferramenta no modo administrador!");
                return;
            }
            // Cancelar o teleport e restaurar os valores originais do AEV do cenário
            bool allOk = true;
            for (int i = 0; i < AevFields.Length; i++)
            {
                allOk &= WriteProcessMemory(hProc, new IntPtr(addr.ToInt64() + AevFields[i].Offset), _origBackups[i], AevFields[i].Length, out _);
            }
            allOk &= WriteProcessMemory(hProc, addr, _origTeleport, _origTeleport.Length, out _);
            CloseHandle(hProc);
            if (allOk)
            {
                ShowStatus("Teleport cancelado!");
                _cenarioNaoFuncionaTeleport = false;
                _ultimoStageLabelLido = null;
                _lastInjectedAddr = 0;
                _origBackups = null;
                _origTeleport = null;
            }
            else
            {
                ShowStatus("Erro ao cancelar! Reinicie a fase e tente novamente!");
            }
        }

        private const int MEM_PRIVATE = 0x20000;
        private static bool IsReadableProtect(uint protect) => protect == 0x02 || protect == 0x04 || protect == 0x20 || protect == 0x40 || protect == 0x80;

        // Collect committed, readable regions
        private static List<Tuple<long, long>> CollectRegions(IntPtr hProc, int mode)
        {
            var regions = new List<Tuple<long, long>>();
            long current = 0;
            int mbiSize = Marshal.SizeOf<MEMORY_BASIC_INFORMATION>();
            while (true)
            {
                int r = VirtualQueryEx(hProc, new IntPtr(current), out MEMORY_BASIC_INFORMATION mbi, mbiSize);
                if (r == 0)
                {
                    break;
                }
                long baseAddr = mbi.BaseAddress.ToInt64();
                long regionSize = mbi.RegionSize.ToInt64();
                if (mbi.State == 0x1000 && regionSize > 0 && IsReadableProtect(mbi.Protect))
                {
                    bool isPrivate = mbi.Type == MEM_PRIVATE;
                    bool include = (mode == 0) || (mode == 1 && isPrivate) || (mode == 2 && !isPrivate);
                    if (include)
                    {
                        regions.Add(Tuple.Create(baseAddr, regionSize));
                    }       
                }
                long next = baseAddr + regionSize;
                if (next <= current) 
                {
                    break;
                }
                current = next;
                if (current < 0) 
                {
                    break;
                }
            }
            return regions;
        }

        // Busca direta de um único padrão de bytes na memória
        private static IntPtr SearchPatternDirect(IntPtr hProc, byte[] pattern)
        {
            // Tentar até 3 vezes para encontrar as coordenadas do cenário na memória
            for (int tentativa = 1; tentativa <= 3; tentativa++)
            {
                // Primeira passagem: regiões MEM_PRIVATE mais rápidas de acessar
                IntPtr found = ScanPatternInRegions(hProc, pattern, CollectRegions(hProc, 1));
                if (found != IntPtr.Zero) 
                {
                    return found;
                }

                // Fallback: regiões não-privadas mais lentas de acessar
                found = ScanPatternInRegions(hProc, pattern, CollectRegions(hProc, 2));
                if (found != IntPtr.Zero) 
                {
                    return found;
                }

                // Se não encontrou, aguardar um pouco antes de tentar novamente
                if (tentativa < 3)
                {
                    Thread.Sleep(100);
                }
            }
            return IntPtr.Zero;
        }

        private static IntPtr ScanPatternInRegions(IntPtr hProc, byte[] pattern, List<Tuple<long, long>> regions)
        {
            int patternLen = pattern.Length;
            foreach (var reg in regions)
            {
                long baseAddr = reg.Item1;
                long regionSize = reg.Item2;
                long offset = 0;
                while (offset < regionSize)
                {
                    int overlap = patternLen - 1;
                    int chunkSize = (int)Math.Min(4 * 1024 * 1024 - overlap, regionSize - offset);
                    if (chunkSize <= 0) 
                    {
                        chunkSize = 1;
                    }
                    byte[] buf = new byte[chunkSize + overlap];
                    if (!(ReadProcessMemory(hProc, new IntPtr(baseAddr + offset), buf, buf.Length, out int read) && read > 0))
                    {
                        offset += chunkSize;
                        continue;
                    }
                    if (read <= 0) 
                    { 
                        offset += chunkSize;
                        continue;
                    }

                    // Busca simples de padrão no buffer lido
                    int searchLimit = read - patternLen;
                    if (searchLimit < 0) 
                    {
                        searchLimit = 0;
                    }
                    for (int i = 0; i <= searchLimit; i++)
                    {
                        bool match = true;
                        for (int j = 0; j < patternLen; j++)
                        {
                            if (buf[i + j] != pattern[j])
                            {
                                match = false;
                                break;
                            }
                        }
                        if (match)
                        {
                            return new IntPtr(baseAddr + offset + i);
                        }
                    }
                    offset += chunkSize;
                }
            }
            return IntPtr.Zero;
        }

        [STAThread]
        static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }
}
