using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;

namespace Pinhosoft.HackedOS.Win32Desktops
{
    class Program
    {
        private const uint GENERIC_ALL = 0x10000000;
        private const uint DESKTOP_ALL_ACCESS = 0x000F01FF;
        private const uint CREATE_NEW_CONSOLE = 0x00000010;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct STARTUPINFO
        {
            public int cb;
            public string lpReserved;
            public string lpDesktop;
            public string lpTitle;
            public int dwX;
            public int dwY;
            public int dwXSize;
            public int dwYSize;
            public int dwXCountChars;
            public int dwYCountChars;
            public int dwFillAttribute;
            public int dwFlags;
            public short wShowWindow;
            public short cbReserved2;
            public IntPtr lpReserved2;
            public IntPtr hStdInput;
            public IntPtr hStdOutput;
            public IntPtr hStdError;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct PROCESS_INFORMATION
        {
            public IntPtr hProcess;
            public IntPtr hThread;
            public int dwProcessId;
            public int dwThreadId;
        }

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern IntPtr CreateDesktop(
            string lpszDesktop,
            string lpszDevice,
            IntPtr pDevmode,
            uint dwFlags,
            uint dwDesiredAccess,
            IntPtr lpsa);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern IntPtr OpenDesktop(
            string lpszDesktop,
            uint dwFlags,
            bool fInherit,
            uint dwDesiredAccess);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern IntPtr OpenInputDesktop(
            uint dwFlags,
            bool fInherit,
            uint dwDesiredAccess);

        [DllImport("user32.dll", SetLastError = true)]
        static extern bool SwitchDesktop(IntPtr hDesktop);

        [DllImport("user32.dll", SetLastError = true)]
        static extern bool CloseDesktop(IntPtr hDesktop);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern bool GetUserObjectInformation(
            IntPtr hObj,
            int nIndex,
            IntPtr pvInfo,
            int nLength,
            out int lpnLengthNeeded);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern bool CreateProcess(
            string lpApplicationName,
            string lpCommandLine,
            IntPtr lpProcessAttributes,
            IntPtr lpThreadAttributes,
            bool bInheritHandles,
            uint dwCreationFlags,
            IntPtr lpEnvironment,
            string lpCurrentDirectory,
            ref STARTUPINFO lpStartupInfo,
            out PROCESS_INFORMATION lpProcessInformation);

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool CloseHandle(IntPtr hObject);

        private const int UOI_NAME = 2;

        private static readonly string StateFile = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Pinhosoft",
            "win32_hackedos.state"
        );

        private static string _originalDesktopName = "Default";
        private static string _activeDesktopName = "";

        static void Main(string[] args)
        {
            Console.Title = "HackedOS - Win32 Desktop Engine";

            IntPtr hInput = OpenInputDesktop(0, false, GENERIC_ALL);
            if (hInput != IntPtr.Zero)
            {
                string nomeInput = ObterNomeDesktop(hInput);
                if (!string.IsNullOrEmpty(nomeInput))
                {
                    _activeDesktopName = nomeInput;
                }
                CloseDesktop(hInput);
            }

            CarregarEstado();

            // Permite lancar o HackedOS ja dentro de um desktop especifico:
            // hackedos.exe --session <desktopAtual> <desktopOriginal>
            if (args.Length >= 3 && args[0] == "--session")
            {
                _activeDesktopName = args[1];
                _originalDesktopName = args[2];
                GuardarEstado(_originalDesktopName, _activeDesktopName);
            }
            else if (args.Length > 0)
            {
                ExecutarComando(args[0].Trim().ToLowerInvariant());
                return;
            }

            Console.WriteLine("============================================================");
            Console.WriteLine("             HACKED OS - WIN32 DESKTOP SHELL");
            Console.WriteLine("============================================================");
            Console.WriteLine("Desktop atual   : " + (_activeDesktopName == "" ? "Default" : _activeDesktopName));
            Console.WriteLine("Desktop original: " + _originalDesktopName);
            Console.WriteLine("Comandos: hackedstart | hackcmd | hackedclose | hackeddelete | cls | exit");
            Console.WriteLine();

            while (true)
            {
                Console.ForegroundColor = ConsoleColor.Green;
                Console.Write("HackedOS> ");
                Console.ResetColor();

                string linha = Console.ReadLine();
                if (linha == null) break;

                string cmd = linha.Trim().ToLowerInvariant();
                if (string.IsNullOrEmpty(cmd)) continue;

                if (cmd == "exit") break;
                if (cmd == "cls") { Console.Clear(); continue; }

                ExecutarComando(cmd);
            }
        }

        static void ExecutarComando(string cmd)
        {
            switch (cmd)
            {
                case "hackedstart":
                    CmdHackedStart();
                    break;
                case "hackcmd":
                    CmdHackCmd();
                    break;
                case "hackedclose":
                    CmdHackedClose();
                    break;
                case "hackeddelete":
                    CmdHackedDelete();
                    break;
                default:
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine("Comando desconhecido: '" + cmd + "'");
                    Console.ResetColor();
                    break;
            }
        }

        // 1. Cria desktop Win32, abre o HackedOS nela com CREATE_NEW_CONSOLE e faz SwitchDesktop
        static void CmdHackedStart()
        {
            IntPtr hOrig = OpenInputDesktop(0, false, GENERIC_ALL);
            string origName = "Default";
            if (hOrig != IntPtr.Zero)
            {
                string n = ObterNomeDesktop(hOrig);
                if (!string.IsNullOrEmpty(n)) origName = n;
                CloseDesktop(hOrig);
            }

            string deskName = "HackedDesk_" + Guid.NewGuid().ToString("N").Substring(0, 8);
            IntPtr hNewDesk = CreateDesktop(deskName, null, IntPtr.Zero, 0, DESKTOP_ALL_ACCESS, IntPtr.Zero);
            if (hNewDesk == IntPtr.Zero)
            {
                Console.WriteLine("Erro em CreateDesktop: " + Marshal.GetLastWin32Error());
                return;
            }

            string exePath = Process.GetCurrentProcess().MainModule.FileName;
            string fullDesk = "WinSta0\\" + deskName;
            string cmdLine = "\"" + exePath + "\" --session " + deskName + " " + origName;

            bool ok = LancarProcessoEmDesktop(exePath, cmdLine, fullDesk, "HackedOS [" + deskName + "]");
            if (!ok)
            {
                CloseDesktop(hNewDesk);
                return;
            }

            Thread.Sleep(400);

            if (!SwitchDesktop(hNewDesk))
            {
                Console.WriteLine("Erro em SwitchDesktop: " + Marshal.GetLastWin32Error());
                CloseDesktop(hNewDesk);
                return;
            }

            _originalDesktopName = origName;
            _activeDesktopName = deskName;
            GuardarEstado(origName, deskName);

            CloseDesktop(hNewDesk);
        }

        // 2. Abre o cmd.exe na desktop atual com nova consola
        static void CmdHackCmd()
        {
            string targetDeskName = !string.IsNullOrEmpty(_activeDesktopName) ? _activeDesktopName : _originalDesktopName;
            string fullDesk = "WinSta0\\" + targetDeskName;
            string cmdPath = Path.Combine(Environment.SystemDirectory, "cmd.exe");
            string cmdLine = "\"" + cmdPath + "\" /k title HackedOS CMD [" + targetDeskName + "] && echo [HackedOS] Desktop: " + targetDeskName;

            Console.WriteLine("A abrir CMD em " + fullDesk + "...");
            LancarProcessoEmDesktop(cmdPath, cmdLine, fullDesk, "HackedOS CMD");
        }

        // 3. Faz switch para a desktop normal e fecha esta instancia do HackedOS
        static void CmdHackedClose()
        {
            string targetOrig = string.IsNullOrEmpty(_originalDesktopName) ? "Default" : _originalDesktopName;
            IntPtr hOrig = OpenDesktop(targetOrig, 0, false, DESKTOP_ALL_ACCESS);
            if (hOrig != IntPtr.Zero)
            {
                SwitchDesktop(hOrig);
                CloseDesktop(hOrig);
            }

            Environment.Exit(0);
        }

        // 4. Volta para a desktop normal, tenta fechar o desktop criado e encerra
        static void CmdHackedDelete()
        {
            string targetOrig = string.IsNullOrEmpty(_originalDesktopName) ? "Default" : _originalDesktopName;
            string deskToClose = _activeDesktopName;

            IntPtr hOrig = OpenDesktop(targetOrig, 0, false, DESKTOP_ALL_ACCESS);
            if (hOrig != IntPtr.Zero)
            {
                SwitchDesktop(hOrig);
                CloseDesktop(hOrig);
            }

            Thread.Sleep(250);

            if (!string.IsNullOrEmpty(deskToClose) && !string.Equals(deskToClose, targetOrig, StringComparison.OrdinalIgnoreCase))
            {
                IntPtr hTarget = OpenDesktop(deskToClose, 0, false, DESKTOP_ALL_ACCESS);
                if (hTarget != IntPtr.Zero)
                {
                    CloseDesktop(hTarget);
                }
            }

            if (File.Exists(StateFile))
            {
                try { File.Delete(StateFile); } catch { }
            }

            Environment.Exit(0);
        }

        static bool LancarProcessoEmDesktop(string appName, string commandLine, string desktopPath, string title)
        {
            STARTUPINFO si = new STARTUPINFO();
            si.cb = Marshal.SizeOf(typeof(STARTUPINFO));
            si.lpDesktop = desktopPath;
            si.lpTitle = title;

            PROCESS_INFORMATION pi;
            bool ok = CreateProcess(
                appName,
                commandLine,
                IntPtr.Zero,
                IntPtr.Zero,
                false,
                CREATE_NEW_CONSOLE,
                IntPtr.Zero,
                null,
                ref si,
                out pi
            );

            if (!ok)
            {
                Console.WriteLine("Erro em CreateProcess (" + desktopPath + "): " + Marshal.GetLastWin32Error());
                return false;
            }

            if (pi.hThread != IntPtr.Zero) CloseHandle(pi.hThread);
            if (pi.hProcess != IntPtr.Zero) CloseHandle(pi.hProcess);
            return true;
        }

        static string ObterNomeDesktop(IntPtr hDesk)
        {
            if (hDesk == IntPtr.Zero) return "";
            int needed;
            GetUserObjectInformation(hDesk, UOI_NAME, IntPtr.Zero, 0, out needed);
            if (needed <= 0) return "";

            IntPtr buf = Marshal.AllocHGlobal(needed);
            try
            {
                if (GetUserObjectInformation(hDesk, UOI_NAME, buf, needed, out needed))
                {
                    return Marshal.PtrToStringUni(buf) ?? "";
                }
            }
            finally
            {
                Marshal.FreeHGlobal(buf);
            }
            return "";
        }

        static void GuardarEstado(string origName, string activeName)
        {
            string dir = Path.GetDirectoryName(StateFile);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            File.WriteAllText(StateFile, origName + "|" + activeName);
        }

        static void CarregarEstado()
        {
            if (!File.Exists(StateFile)) return;
            string[] parts = File.ReadAllText(StateFile).Split('|');
            if (parts.Length >= 2)
            {
                if (!string.IsNullOrEmpty(parts[0])) _originalDesktopName = parts[0];
                if (!string.IsNullOrEmpty(parts[1])) _activeDesktopName = parts[1];
            }
        }
    }
}