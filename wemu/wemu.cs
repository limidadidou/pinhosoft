using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Windows.Forms;

namespace Pinhosoft.Wemu.WSNS
{
    // -------------------------------------------------------------------------
    // 1. CPU & Memoria Virtual Emulada da WSNS
    // -------------------------------------------------------------------------
    internal sealed class WemuCpuEngine
    {
        public ulong Cycles { get; private set; }
        public ushort InstructionPointer { get; private set; }
        public byte LastInterruptVector { get; private set; }
        public string Mode { get; private set; }
        public bool Halted { get; private set; }

        private readonly byte[] _ram;
        private readonly Stack<ushort> _callStack;
        private readonly Dictionary<byte, string> _ivt;

        public WemuCpuEngine(int ramBytes)
        {
            _ram = new byte[ramBytes];
            _callStack = new Stack<ushort>();
            _ivt = new Dictionary<byte, string>();
            Reset();
        }

        public void Reset()
        {
            Cycles = 0;
            InstructionPointer = 0x1000;
            LastInterruptVector = 0x00;
            Mode = "WSNS-PROTECTED-EMUL";
            Halted = false;
            _callStack.Clear();

            _ivt[0x10] = "WSNS_VIDEO_OUT";
            _ivt[0x13] = "WSNS_VFS_IO";
            _ivt[0x21] = "WSNS_SYSCALL_DISPATCH";
            _ivt[0x2A] = "WSNS_PROC_SCHED";
        }

        public void Step(string opName, uint cost)
        {
            if (Halted) return;
            Cycles += cost;
            InstructionPointer = (ushort)((InstructionPointer + (ushort)(cost * 3)) & 0xFFFF);
        }

        public string TriggerInterrupt(byte vector, string detail)
        {
            LastInterruptVector = vector;
            Cycles += 15;
            if (_callStack.Count < 64)
            {
                _callStack.Push(InstructionPointer);
            }
            string handler = _ivt.ContainsKey(vector) ? _ivt[vector] : "WSNS_DEFAULT_ISR";
            return string.Format("[INT 0x{0:X2}] -> {1} ({2})", vector, handler, detail);
        }

        public int WriteMem(int addr, byte[] data)
        {
            if (data == null || data.Length == 0) return 0;
            int safeAddr = Math.Abs(addr) % _ram.Length;
            int written = 0;
            for (int i = 0; i < data.Length; i++)
            {
                _ram[(safeAddr + i) % _ram.Length] = data[i];
                written++;
            }
            Cycles += (ulong)(written / 4 + 1);
            return written;
        }

        public string ReadMemHex(int addr, int length)
        {
            int safeAddr = Math.Abs(addr) % _ram.Length;
            int len = Math.Max(1, Math.Min(64, length));
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < len; i++)
            {
                if (i > 0 && i % 16 == 0) sb.Append(" | ");
                sb.Append(_ram[(safeAddr + i) % _ram.Length].ToString("X2")).Append(" ");
            }
            return sb.ToString().TrimEnd();
        }

        public void Halt()
        {
            Halted = true;
            TriggerInterrupt(0x2A, "CPU_HALT");
        }
    }

    // -------------------------------------------------------------------------
    // 2. Sistema de Ficheiros Virtual (VFS) da WSNS
    // -------------------------------------------------------------------------
    internal sealed class WemuVfs
    {
        private readonly Dictionary<string, string> _files;
        private readonly HashSet<string> _dirs;
        public string CurrentDir { get; private set; }

        public WemuVfs()
        {
            _files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            _dirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HostRootDir = GetDefaultHostRoot();
            Reset();
        }

        private static string GetDefaultHostRoot()
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            if (string.IsNullOrWhiteSpace(baseDir))
            {
                baseDir = Directory.GetCurrentDirectory();
            }
            return Path.Combine(baseDir, "wsns_disk");
        }

        public void Reset()
        {
            _files.Clear();
            _dirs.Clear();
            CurrentDir = "/wsns";

            _dirs.Add("/");
            _dirs.Add("/wsns");
            _dirs.Add("/wsns/bin");
            _dirs.Add("/wsns/etc");
            _dirs.Add("/wsns/var");
            _dirs.Add("/wsns/home");

            WriteFile("/wsns/etc/motd.txt", "Bem-vindo ao Wemu Super Native Shell (WSNS) v2.1 - Host + VFS Integrados.");
            WriteFile("/wsns/etc/wsns.conf", "shell=wsns\nemulation_mode=strict\nmax_jobs=32\nhost_lookup=true");
            WriteFile("/wsns/etc/autorun.config", "");
            WriteFile("/wsns/home/readme.txt", "Usa 'help' para comandos, 'find' para procurar no PC real e 'run' para scripts .wsns.");
            WriteFile(
                "/wsns/home/demo.wsns",
                "# Script de demonstracao WSNS\r\n" +
                "echo A iniciar diagnostico WSNS para: $1\r\n" +
                "poke 0x2000 $1\r\n" +
                "mem 0x2000 16\r\n" +
                "repeat $2\r\n" +
                "  spawn wsns_worker\r\n" +
                "endrepeat\r\n" +
                "ps\r\n"
            );
        }

        public string NormalizePath(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return CurrentDir;
            string p = path.Replace('\\', '/').Trim();
            if (!p.StartsWith("/"))
            {
                p = CurrentDir.TrimEnd('/') + "/" + p;
            }

            string[] parts = p.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
            List<string> stack = new List<string>();
            foreach (string part in parts)
            {
                if (part == ".") continue;
                if (part == "..")
                {
                    if (stack.Count > 0) stack.RemoveAt(stack.Count - 1);
                }
                else
                {
                    stack.Add(part);
                }
            }
            return "/" + string.Join("/", stack.ToArray());
        }

        public bool ChangeDir(string path, out string error)
        {
            string norm = NormalizePath(path);
            if (_dirs.Contains(norm))
            {
                CurrentDir = norm;
                error = null;
                return true;
            }
            error = "Diretorio inexistente no VFS: " + norm;
            return false;
        }

        public string HostRootDir { get; private set; }

        // No construtor de WemuVfs:
        // HostRootDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "wsns_disk");

        public string ToHostPath(string vfsPath)
        {
            string norm = NormalizePath(vfsPath);
            string rel = norm.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
            if (string.IsNullOrEmpty(rel))
            {
                return HostRootDir;
            }
            return Path.Combine(HostRootDir, rel);
        }

        public bool MakeDir(string path, out string error)
        {
            string norm = NormalizePath(path);
            if (_files.ContainsKey(norm))
            {
                error = "Ja existe um ficheiro com esse nome: " + norm;
                return false;
            }

            _dirs.Add(norm);

            try
            {
                string hostDir = ToHostPath(norm);
                Directory.CreateDirectory(hostDir);
            }
            catch (Exception ex)
            {
                error = "Criado no VFS, mas falhou no disco do PC: " + ex.Message;
                return false;
            }

            error = null;
            return true;
        }

        public void WriteFile(string path, string content, bool append = false)
        {
            string norm = NormalizePath(path);
            EnsureParentDirs(norm);
            if (append && _files.ContainsKey(norm))
            {
                _files[norm] = _files[norm] + Environment.NewLine + (content ?? "");
            }
            else
            {
                _files[norm] = content ?? "";
            }
        }

        public bool ReadFile(string path, out string content, out string error)
        {
            string norm = NormalizePath(path);
            if (_files.TryGetValue(norm, out content))
            {
                error = null;
                return true;
            }
            content = null;
            error = "Ficheiro nao encontrado no VFS: " + norm;
            return false;
        }

        public bool RemoveFile(string path, out string error)
        {
            string norm = NormalizePath(path);
            if (_files.Remove(norm))
            {
                error = null;
                return true;
            }
            error = "Nao foi possivel remover (nao encontrado): " + norm;
            return false;
        }

        public string ListDir(string path)
        {
            string norm = NormalizePath(path);
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("Listagem VFS: " + norm);

            string prefix = norm == "/" ? "/" : norm + "/";
            int depth = prefix.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries).Length;

            foreach (string d in _dirs)
            {
                if (d == norm || !d.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
                int dDepth = d.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries).Length;
                if (dDepth == depth)
                {
                    sb.AppendLine("  <DIR>  " + d);
                }
            }

            foreach (KeyValuePair<string, string> kv in _files)
            {
                string f = kv.Key;
                if (!f.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
                int fDepth = f.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries).Length;
                if (fDepth == depth)
                {
                    sb.AppendLine(string.Format("  {0,6}B  {1}", (kv.Value ?? "").Length, f));
                }
            }

            return sb.ToString().TrimEnd();
        }

        private void EnsureParentDirs(string filePath)
        {
            int idx = filePath.LastIndexOf('/');
            if (idx <= 0)
            {
                _dirs.Add("/");
                return;
            }
            string parent = filePath.Substring(0, idx);
            string[] parts = parent.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
            StringBuilder cur = new StringBuilder();
            _dirs.Add("/");
            foreach (string part in parts)
            {
                cur.Append("/").Append(part);
                _dirs.Add(cur.ToString());
            }
        }
    }

    // -------------------------------------------------------------------------
    // 3. Nucleo da Wemu Super Native Shell (WSNS) com Pesquisa no Host PC
    // -------------------------------------------------------------------------
    internal sealed class WemuSuperNativeShell
    {
        public WemuCpuEngine Cpu { get; private set; }
        public WemuVfs Vfs { get; private set; }
        public Dictionary<string, string> Env { get; private set; }
        public Dictionary<string, string> Aliases { get; private set; }
        public List<string> History { get; private set; }
        public List<string> EmulatedJobs { get; private set; }

        public WemuSuperNativeShell()
        {
            Cpu = new WemuCpuEngine(65536);
            Vfs = new WemuVfs();
            Env = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            Aliases = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            History = new List<string>();
            EmulatedJobs = new List<string>();
            BootEnvironment(false);
        }

        public string BootEnvironment(bool runAutorun = true)
        {
            Cpu.Reset();
            Vfs.Reset();
            Env.Clear();
            Aliases.Clear();
            EmulatedJobs.Clear();

            Env["WSNS_VERSION"] = "2.1-HOST-FS";
            Env["WSNS_HOST"] = Environment.MachineName;
            Env["WSNS_USER"] = Environment.UserName;
            Env["PATH"] = "/wsns/bin;/usr/bin";

            Aliases["ll"] = "ls";
            Aliases["cls"] = "clear";
            Aliases["info"] = "cpu";

            EmulatedJobs.Add("PID 100 | wsns_initd | RUNNING | ring=0");
            EmulatedJobs.Add("PID 104 | wsns_vfsd  | RUNNING | ring=1");
            EmulatedJobs.Add("PID 112 | wsns_busd  | RUNNING | ring=1");

            Cpu.TriggerInterrupt(0x21, "WSNS_SHELL_BOOT");

            if (runAutorun)
            {
                return RunAutorunConfig();
            }
            return "";
        }

        private string ResolveHostFile(string rawPath)
        {
            if (string.IsNullOrWhiteSpace(rawPath)) return null;

            string expanded = Environment.ExpandEnvironmentVariables(rawPath.Trim().Trim('"'));
            string[] candidates = expanded.EndsWith(".wsns", StringComparison.OrdinalIgnoreCase)
                ? new[] { expanded }
                : new[] { expanded, expanded + ".wsns" };

            // 1. Caminho direto ou relativo ao diretorio atual do Windows
            foreach (string cand in candidates)
            {
                try
                {
                    string full = Path.GetFullPath(cand);
                    if (File.Exists(full)) return full;
                }
                catch { }
            }

            // 2. Procurar em pastas comuns do computador
            string baseExeDir = AppDomain.CurrentDomain.BaseDirectory;
            string cwdDir = Directory.GetCurrentDirectory();
            string userDir = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

            List<string> searchRoots = new List<string>();
            if (!string.IsNullOrEmpty(cwdDir)) searchRoots.Add(cwdDir);
            if (!string.IsNullOrEmpty(baseExeDir)) searchRoots.Add(baseExeDir);
            if (!string.IsNullOrEmpty(userDir)) searchRoots.Add(userDir);
            if (Directory.Exists(@"D:\Pinhosoft")) searchRoots.Add(@"D:\Pinhosoft");
            if (Directory.Exists(@"C:\Pinhosoft")) searchRoots.Add(@"C:\Pinhosoft");

            string fileNameOnly = Path.GetFileName(expanded);
            if (string.IsNullOrEmpty(fileNameOnly)) return null;

            string[] nameVariants = fileNameOnly.EndsWith(".wsns", StringComparison.OrdinalIgnoreCase)
                ? new[] { fileNameOnly }
                : new[] { fileNameOnly, fileNameOnly + ".wsns" };

            foreach (string root in searchRoots)
            {
                foreach (string nv in nameVariants)
                {
                    try
                    {
                        string directInRoot = Path.Combine(root, nv);
                        if (File.Exists(directInRoot)) return directInRoot;

                        string[] matches = Directory.GetFiles(root, nv, SearchOption.AllDirectories);
                        if (matches != null && matches.Length > 0)
                        {
                            return matches[0];
                        }
                    }
                    catch { }
                }
            }

            return null;
        }

        private bool TryReadFileHostFirst(string pathOrName, out string content, out string sourceLabel)
        {
            string hostPath = ResolveHostFile(pathOrName);
            if (!string.IsNullOrEmpty(hostPath) && File.Exists(hostPath))
            {
                content = File.ReadAllText(hostPath, Encoding.UTF8);
                sourceLabel = hostPath;
                return true;
            }

            string vfsErr;
            if (Vfs.ReadFile(pathOrName, out content, out vfsErr))
            {
                sourceLabel = "VFS:" + Vfs.NormalizePath(pathOrName);
                return true;
            }

            string withExt = pathOrName.EndsWith(".wsns", StringComparison.OrdinalIgnoreCase)
                ? pathOrName
                : pathOrName + ".wsns";
            if (Vfs.ReadFile(withExt, out content, out vfsErr))
            {
                sourceLabel = "VFS:" + Vfs.NormalizePath(withExt);
                return true;
            }

            content = null;
            sourceLabel = null;
            return false;
        }

        public string FindHostFiles(string pattern, string startFolder)
        {
            if (string.IsNullOrWhiteSpace(pattern)) return "Uso: find <padrao_ficheiro> [pasta]";

            string expPattern = Environment.ExpandEnvironmentVariables(pattern.Trim().Trim('"'));
            string root = string.IsNullOrWhiteSpace(startFolder)
                ? Directory.GetCurrentDirectory()
                : Environment.ExpandEnvironmentVariables(startFolder.Trim().Trim('"'));

            if (!Directory.Exists(root))
            {
                return "[FIND ERRO] Pasta nao encontrada no computador: " + root;
            }

            List<string> found = new List<string>();
            try
            {
                string[] files = Directory.GetFiles(root, expPattern, SearchOption.AllDirectories);
                foreach (string f in files)
                {
                    found.Add(f);
                    if (found.Count >= 100) break;
                }
            }
            catch (Exception ex)
            {
                return "[FIND ERRO] " + ex.Message;
            }

            Cpu.Step("CMD_FIND_HOST", 5);
            if (found.Count == 0)
            {
                return "Nenhum ficheiro encontrado para '" + expPattern + "' em " + root;
            }
            return string.Join(Environment.NewLine, found.ToArray());
        }

        public string RunAutorunConfig()
        {
            string raw;
            string sourceLabel;
            if (!TryReadFileHostFirst(@"\wsns\etc\autorun.config", out raw, out sourceLabel))
            {
                return "";
            }

            if (string.IsNullOrWhiteSpace(raw))
            {
                return "";
            }

            string[] lines = raw.Replace("\r\n", "\n").Split('\n');
            StringBuilder outSb = new StringBuilder();

            foreach (string rawLine in lines)
            {
                string line = rawLine.Trim();
                if (string.IsNullOrEmpty(line) || line.StartsWith("#") || line.StartsWith("//"))
                {
                    continue;
                }

                List<string> parts = Tokenize(ExpandVars(line));
                if (parts.Count == 0) continue;

                string target = parts[0];
                string[] targetArgs = parts.Count > 1 ? parts.GetRange(1, parts.Count - 1).ToArray() : new string[0];

                string dummyContent, dummySource;
                bool isScript = target.EndsWith(".wsns", StringComparison.OrdinalIgnoreCase) ||
                                TryReadFileHostFirst(target, out dummyContent, out dummySource);

                string execResult;
                if (isScript)
                {
                    execResult = ExecuteWsnsScript(target, targetArgs);
                }
                else
                {
                    execResult = ExecutePipeline(line);
                }

                if (execResult == "__CLEAR__")
                {
                    return "__CLEAR__";
                }
                if (!string.IsNullOrEmpty(execResult))
                {
                    outSb.AppendLine(execResult);
                }
            }

            return outSb.ToString().TrimEnd();
        }

        public string Prompt
        {
            get { return string.Format("WSNS:{0} ({1})> ", Vfs.CurrentDir, Cpu.Cycles); }
        }

        public string ExecutePipeline(string rawLine)
        {
            if (string.IsNullOrWhiteSpace(rawLine)) return "";
            string line = rawLine.Trim();
            History.Add(line);

            string[] stages = line.Split('|');
            string currentInput = "";

            for (int i = 0; i < stages.Length; i++)
            {
                string stage = stages[i].Trim();
                if (string.IsNullOrEmpty(stage)) continue;

                bool append = false;
                string redirectTarget = null;
                int idxAppend = stage.IndexOf(">>", StringComparison.Ordinal);
                int idxWrite = stage.IndexOf('>');

                if (idxAppend >= 0)
                {
                    append = true;
                    redirectTarget = stage.Substring(idxAppend + 2).Trim();
                    stage = stage.Substring(0, idxAppend).Trim();
                }
                else if (idxWrite >= 0)
                {
                    append = false;
                    redirectTarget = stage.Substring(idxWrite + 1).Trim();
                    stage = stage.Substring(0, idxWrite).Trim();
                }

                string stageOutput = ExecuteSingleCommand(stage, currentInput);

                if (!string.IsNullOrEmpty(redirectTarget))
                {
                    Vfs.WriteFile(redirectTarget, stageOutput, append);
                    Cpu.Step("VFS_REDIRECT", 4);
                    currentInput = "[Gravado em VFS: " + Vfs.NormalizePath(redirectTarget) + "]";
                }
                else
                {
                    currentInput = stageOutput;
                }
            }

            return currentInput ?? "";
        }

        private string ExecuteSingleCommand(string stage, string pipedInput)
        {
            if (Cpu.Halted && !stage.Equals("reboot", StringComparison.OrdinalIgnoreCase))
            {
                return "[HALTED] CPU emulada parada. Usa 'reboot' para reiniciar a WSNS.";
            }

            string expanded = ExpandVars(stage);
            List<string> tokens = Tokenize(expanded);
            if (tokens.Count == 0) return pipedInput ?? "";

            string cmd = tokens[0].ToLowerInvariant();
            if (Aliases.ContainsKey(cmd))
            {
                string aliasTarget = Aliases[cmd];
                string rest = expanded.Length > tokens[0].Length ? expanded.Substring(tokens[0].Length) : "";
                return ExecuteSingleCommand(aliasTarget + rest, pipedInput);
            }

            List<string> args = new List<string>();
            for (int i = 1; i < tokens.Count; i++) args.Add(tokens[i]);

            switch (cmd)
            {
                case "help":
                    Cpu.Step("CMD_HELP", 2);
                    return BuildHelpText();

                case "clear":
                    Cpu.Step("CMD_CLEAR", 1);
                    return "__CLEAR__";

                case "cpu":
                    Cpu.Step("CMD_CPU", 2);
                    return string.Format(
                        "WSNS Emulated CPU State:\r\n  Mode   : {0}\r\n  IP     : 0x{1:X4}\r\n  Cycles : {2}\r\n  LastIRQ: 0x{3:X2}\r\n  Halted : {4}",
                        Cpu.Mode, Cpu.InstructionPointer, Cpu.Cycles, Cpu.LastInterruptVector, Cpu.Halted);

                case "mem":
                    int addr = 0;
                    int len = 32;
                    if (args.Count >= 1) ParseHexOrDec(args[0], out addr);
                    if (args.Count >= 2) int.TryParse(args[1], out len);
                    Cpu.Step("CMD_MEM", 3);
                    return string.Format("RAM[0x{0:X4}..]: {1}", Math.Abs(addr) % 65536, Cpu.ReadMemHex(addr, len));

                case "poke":
                    if (args.Count < 2) return "Uso: poke <addr_hex_ou_dec> <texto>";
                    int pokeAddr;
                    ParseHexOrDec(args[0], out pokeAddr);
                    string payload = string.Join(" ", args.GetRange(1, args.Count - 1).ToArray());
                    byte[] bytes = Encoding.ASCII.GetBytes(payload);
                    int n = Cpu.WriteMem(pokeAddr, bytes);
                    return string.Format("Escritos {0} bytes na RAM emulada em 0x{1:X4}.", n, Math.Abs(pokeAddr) % 65536);

                case "irq":
                    byte vec = 0x21;
                    if (args.Count >= 1)
                    {
                        int vTmp;
                        if (ParseHexOrDec(args[0], out vTmp)) vec = (byte)(vTmp & 0xFF);
                    }
                    string det = args.Count >= 2 ? string.Join(" ", args.GetRange(1, args.Count - 1).ToArray()) : "MANUAL_IRQ";
                    return Cpu.TriggerInterrupt(vec, det);

                case "pwd":
                    Cpu.Step("CMD_PWD", 1);
                    return Vfs.CurrentDir;

                case "cd":
                    string errCd;
                    string dest = args.Count > 0 ? args[0] : "/wsns";
                    Cpu.Step("CMD_CD", 2);
                    return Vfs.ChangeDir(dest, out errCd) ? Vfs.CurrentDir : "[ERRO] " + errCd;

                case "ls":
                    Cpu.Step("CMD_LS", 3);
                    return Vfs.ListDir(args.Count > 0 ? args[0] : Vfs.CurrentDir);

                case "mkdir":
                    if (args.Count < 1) return "Uso: mkdir <caminho>";
                    string errMk;
                    Cpu.Step("CMD_MKDIR", 3);
                    return Vfs.MakeDir(args[0], out errMk) ? "Diretorio criado: " + Vfs.NormalizePath(args[0]) : "[ERRO] " + errMk;

                case "cat":
                    if (args.Count < 1) return !string.IsNullOrEmpty(pipedInput) ? pipedInput : "Uso: cat <ficheiro>";
                    string content, srcLabel;
                    Cpu.Step("CMD_CAT", 3);
                    return TryReadFileHostFirst(args[0], out content, out srcLabel)
                        ? content
                        : "[ERRO] Ficheiro nao encontrado no computador nem no VFS: " + args[0];

                case "write":
                    if (args.Count < 2) return "Uso: write <ficheiro> <texto>";
                    string txt = string.Join(" ", args.GetRange(1, args.Count - 1).ToArray());
                    Vfs.WriteFile(args[0], txt, false);
                    Cpu.Step("CMD_WRITE", 4);
                    return "Gravado em " + Vfs.NormalizePath(args[0]);

                case "rm":
                    if (args.Count < 1) return "Uso: rm <ficheiro>";
                    string errRm;
                    Cpu.Step("CMD_RM", 3);
                    return Vfs.RemoveFile(args[0], out errRm) ? "Removido: " + Vfs.NormalizePath(args[0]) : "[ERRO] " + errRm;

                case "find":
                    string pat = args.Count >= 1 ? args[0] : "*.wsns";
                    string folder = args.Count >= 2 ? args[1] : null;
                    return FindHostFiles(pat, folder);

                case "run":
                    if (args.Count < 1) return "Uso: run <ficheiro.wsns> [args...]";
                    string[] sArgs = args.Count > 1 ? args.GetRange(1, args.Count - 1).ToArray() : new string[0];
                    return ExecuteWsnsScript(args[0], sArgs);

                case "autorun":
                    Cpu.Step("CMD_AUTORUN", 3);
                    string arOut = RunAutorunConfig();
                    return string.IsNullOrEmpty(arOut) ? "[AUTORUN] autorun.config vazio ou nao encontrado." : arOut;

                case "env":
                    Cpu.Step("CMD_ENV", 2);
                    if (args.Count == 0)
                    {
                        StringBuilder sb = new StringBuilder();
                        foreach (KeyValuePair<string, string> kv in Env)
                            sb.AppendLine(kv.Key + "=" + kv.Value);
                        return sb.ToString().TrimEnd();
                    }
                    string joined = string.Join(" ", args.ToArray());
                    int eq = joined.IndexOf('=');
                    if (eq <= 0) return "Uso: env [NOME=VALOR]";
                    string k = joined.Substring(0, eq).Trim();
                    string v = joined.Substring(eq + 1);
                    Env[k] = v;
                    return k + "=" + v;

                case "alias":
                    Cpu.Step("CMD_ALIAS", 2);
                    if (args.Count == 0)
                    {
                        StringBuilder sb = new StringBuilder();
                        foreach (KeyValuePair<string, string> kv in Aliases)
                            sb.AppendLine(kv.Key + " -> " + kv.Value);
                        return sb.ToString().TrimEnd();
                    }
                    string aj = string.Join(" ", args.ToArray());
                    int aeq = aj.IndexOf('=');
                    if (aeq <= 0) return "Uso: alias nome=comando";
                    string ak = aj.Substring(0, aeq).Trim().ToLowerInvariant();
                    string av = aj.Substring(aeq + 1).Trim();
                    Aliases[ak] = av;
                    return "Alias definido: " + ak + " -> " + av;

                case "ps":
                    Cpu.Step("CMD_PS", 2);
                    return string.Join(Environment.NewLine, EmulatedJobs.ToArray());

                case "spawn":
                    if (args.Count < 1) return "Uso: spawn <nome_tarefa>";
                    int pid = 200 + EmulatedJobs.Count * 4;
                    string job = string.Format("PID {0} | {1} | RUNNING | ring=2", pid, args[0]);
                    EmulatedJobs.Add(job);
                    Cpu.Step("CMD_SPAWN", 6);
                    return Cpu.TriggerInterrupt(0x2A, "SPAWN_" + args[0]) + "\r\n" + job;

                case "echo":
                    Cpu.Step("CMD_ECHO", 1);
                    if (args.Count > 0) return string.Join(" ", args.ToArray());
                    return pipedInput ?? "";

                case "history":
                    Cpu.Step("CMD_HISTORY", 2);
                    StringBuilder hs = new StringBuilder();
                    for (int i = 0; i < History.Count; i++)
                        hs.AppendLine(string.Format("{0,3}: {1}", i + 1, History[i]));
                    return hs.ToString().TrimEnd();

                case "hostexec":
                    if (args.Count < 1) return "Uso: hostexec <programa_windows> [args]";
                    Cpu.Step("CMD_HOSTEXEC", 10);
                    return RunHostProcess(args[0], args.Count > 1 ? string.Join(" ", args.GetRange(1, args.Count - 1).ToArray()) : "");

                case "reboot":
                    string bootAutoOut = BootEnvironment(true);
                    if (bootAutoOut == "__CLEAR__") return "__CLEAR__";
                    if (!string.IsNullOrEmpty(bootAutoOut))
                        return "[REBOOT] Wemu Super Native Shell (WSNS) reiniciada.\r\n" + bootAutoOut;
                    return "[REBOOT] Wemu Super Native Shell (WSNS) reiniciada com sucesso.";

                case "halt":
                    Cpu.Halt();
                    return "[HALT] CPU emulada em HALT.";

                default:
                    if (cmd.EndsWith(".wsns", StringComparison.OrdinalIgnoreCase))
                    {
                        return ExecuteWsnsScript(tokens[0], args.ToArray());
                    }
                    Cpu.Step("CMD_UNKNOWN", 1);
                    return "WSNS: comando desconhecido '" + cmd + "'. Escreve 'help'.";
            }
        }

        public string ExecuteWsnsScript(string pathOrName, string[] scriptArgs, int depth = 0)
        {
            if (depth > 8)
            {
                return "[ERRO SCRIPT] Profundidade maxima de execucao de scripts (8) atingida.";
            }

            string rawContent;
            string resolvedSource;
            if (!TryReadFileHostFirst(pathOrName, out rawContent, out resolvedSource))
            {
                return "[ERRO SCRIPT] Ficheiro .wsns nao encontrado no computador nem no VFS: " + pathOrName;
            }

            string[] lines = (rawContent ?? "").Replace("\r\n", "\n").Split('\n');
            StringBuilder output = new StringBuilder();
            output.AppendLine("[SCRIPT] A executar " + resolvedSource + "...");

            int stepBudget = 500;
            int idx = 0;

            while (idx < lines.Length)
            {
                if (--stepBudget <= 0)
                {
                    output.AppendLine("[AVISO SCRIPT] Limite de passos atingido; execucao interrompida.");
                    break;
                }

                string line = lines[idx].Trim();
                idx++;

                if (string.IsNullOrEmpty(line) || line.StartsWith("#") || line.StartsWith("//"))
                {
                    continue;
                }

                if (line.StartsWith("repeat ", StringComparison.OrdinalIgnoreCase))
                {
                    string countExpr = ExpandScriptArgs(line.Substring(7).Trim(), scriptArgs);
                    countExpr = ExpandVars(countExpr);
                    int repeatCount = 0;
                    int.TryParse(countExpr, out repeatCount);
                    repeatCount = Math.Max(0, Math.Min(50, repeatCount));

                    int blockStart = idx;
                    int blockEnd = FindMatchingBlockEnd(lines, blockStart, "repeat", "endrepeat");
                    if (blockEnd < 0)
                    {
                        output.AppendLine("[ERRO SCRIPT] Falta 'endrepeat' em " + resolvedSource);
                        break;
                    }

                    List<string> blockLines = new List<string>();
                    for (int b = blockStart; b < blockEnd; b++) blockLines.Add(lines[b]);

                    for (int r = 0; r < repeatCount; r++)
                    {
                        string subOut = ExecuteScriptLines(blockLines.ToArray(), scriptArgs, depth + 1, ref stepBudget);
                        if (subOut == "__CLEAR__") return "__CLEAR__";
                        if (!string.IsNullOrEmpty(subOut)) output.AppendLine(subOut);
                    }

                    idx = blockEnd + 1;
                    continue;
                }

                if (line.StartsWith("if ", StringComparison.OrdinalIgnoreCase))
                {
                    string condExpr = ExpandScriptArgs(line.Substring(3).Trim(), scriptArgs);
                    condExpr = ExpandVars(condExpr);
                    bool condTrue = EvaluateCondition(condExpr);

                    int blockStart = idx;
                    int endifIdx = FindMatchingBlockEnd(lines, blockStart, "if", "endif");
                    if (endifIdx < 0)
                    {
                        output.AppendLine("[ERRO SCRIPT] Falta 'endif' em " + resolvedSource);
                        break;
                    }

                    int elseIdx = FindElseAtSameLevel(lines, blockStart, endifIdx);
                    List<string> chosen = new List<string>();

                    if (condTrue)
                    {
                        int endTrue = elseIdx >= 0 ? elseIdx : endifIdx;
                        for (int t = blockStart; t < endTrue; t++) chosen.Add(lines[t]);
                    }
                    else if (elseIdx >= 0)
                    {
                        for (int e = elseIdx + 1; e < endifIdx; e++) chosen.Add(lines[e]);
                    }

                    if (chosen.Count > 0)
                    {
                        string branchOut = ExecuteScriptLines(chosen.ToArray(), scriptArgs, depth + 1, ref stepBudget);
                        if (branchOut == "__CLEAR__") return "__CLEAR__";
                        if (!string.IsNullOrEmpty(branchOut)) output.AppendLine(branchOut);
                    }

                    idx = endifIdx + 1;
                    continue;
                }

                string expandedLine = ExpandScriptArgs(line, scriptArgs);
                Cpu.Step("SCRIPT_LINE", 2);
                string res = ExecutePipeline(expandedLine);
                if (res == "__CLEAR__") return "__CLEAR__";
                if (!string.IsNullOrEmpty(res))
                {
                    output.AppendLine(res);
                }
            }

            output.AppendLine("[SCRIPT] Concluido: " + resolvedSource);
            return output.ToString().TrimEnd();
        }

        private string ExecuteScriptLines(string[] lines, string[] scriptArgs, int depth, ref int stepBudget)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < lines.Length; i++)
            {
                if (--stepBudget <= 0)
                {
                    sb.AppendLine("[AVISO SCRIPT] Limite de passos atingido.");
                    break;
                }
                string l = lines[i].Trim();
                if (string.IsNullOrEmpty(l) || l.StartsWith("#") || l.StartsWith("//")) continue;
                string expanded = ExpandScriptArgs(l, scriptArgs);
                Cpu.Step("SCRIPT_STEP", 2);
                string r = ExecutePipeline(expanded);
                if (r == "__CLEAR__") return "__CLEAR__";
                if (!string.IsNullOrEmpty(r)) sb.AppendLine(r);
            }
            return sb.ToString().TrimEnd();
        }

        private static int FindMatchingBlockEnd(string[] lines, int startIdx, string openKw, string closeKw)
        {
            int nest = 1;
            for (int i = startIdx; i < lines.Length; i++)
            {
                string t = lines[i].Trim();
                if (t.StartsWith(openKw + " ", StringComparison.OrdinalIgnoreCase) || t.Equals(openKw, StringComparison.OrdinalIgnoreCase))
                {
                    nest++;
                }
                else if (t.Equals(closeKw, StringComparison.OrdinalIgnoreCase))
                {
                    nest--;
                    if (nest == 0) return i;
                }
            }
            return -1;
        }

        private static int FindElseAtSameLevel(string[] lines, int startIdx, int endifIdx)
        {
            int nest = 0;
            for (int i = startIdx; i < endifIdx; i++)
            {
                string t = lines[i].Trim();
                if (t.StartsWith("if ", StringComparison.OrdinalIgnoreCase)) nest++;
                else if (t.Equals("endif", StringComparison.OrdinalIgnoreCase)) nest--;
                else if (nest == 0 && t.Equals("else", StringComparison.OrdinalIgnoreCase)) return i;
            }
            return -1;
        }

        private static bool EvaluateCondition(string expr)
        {
            if (string.IsNullOrWhiteSpace(expr)) return false;
            int neIdx = expr.IndexOf("!=", StringComparison.Ordinal);
            if (neIdx >= 0)
            {
                string left = expr.Substring(0, neIdx).Trim().Trim('"');
                string right = expr.Substring(neIdx + 2).Trim().Trim('"');
                return !string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
            }

            int eqIdx = expr.IndexOf("==", StringComparison.Ordinal);
            if (eqIdx >= 0)
            {
                string left = expr.Substring(0, eqIdx).Trim().Trim('"');
                string right = expr.Substring(eqIdx + 2).Trim().Trim('"');
                return string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
            }

            return !string.Equals(expr.Trim(), "0", StringComparison.OrdinalIgnoreCase) &&
                   !string.Equals(expr.Trim(), "false", StringComparison.OrdinalIgnoreCase);
        }

        private static string ExpandScriptArgs(string line, string[] args)
        {
            if (string.IsNullOrEmpty(line) || args == null) return line ?? "";
            string result = line.Replace("$*", string.Join(" ", args));
            for (int i = 0; i < args.Length; i++)
            {
                result = result.Replace("$" + (i + 1), args[i]);
            }
            return result;
        }

        private string RunHostProcess(string fileName, string arguments)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = ResolveHostFile(fileName);
                psi.Arguments = arguments;
                psi.UseShellExecute = false;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.CreateNoWindow = true;

                using (Process p = Process.Start(psi))
                {
                    string stdout = p.StandardOutput.ReadToEnd();
                    string stderr = p.StandardError.ReadToEnd();
                    p.WaitForExit(5000);
                    StringBuilder res = new StringBuilder();
                    res.AppendLine("[HOSTEXIT=" + p.ExitCode + "]");
                    if (!string.IsNullOrEmpty(stdout)) res.AppendLine(stdout.TrimEnd());
                    if (!string.IsNullOrEmpty(stderr)) res.AppendLine("[STDERR] " + stderr.TrimEnd());
                    return res.ToString().TrimEnd();
                }
            }
            catch (Exception ex)
            {
                return "[HOSTEXEC ERRO] " + ex.Message;
            }
        }

        private string ExpandVars(string input)
        {
            if (string.IsNullOrEmpty(input)) return "";
            string outStr = input;
            foreach (KeyValuePair<string, string> kv in Env)
            {
                outStr = outStr.Replace("$" + kv.Key, kv.Value);
                outStr = outStr.Replace("%" + kv.Key + "%", kv.Value);
            }
            return Environment.ExpandEnvironmentVariables(outStr);
        }

        private static bool ParseHexOrDec(string s, out int value)
        {
            value = 0;
            if (string.IsNullOrWhiteSpace(s)) return false;
            string t = s.Trim();
            if (t.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            {
                return int.TryParse(t.Substring(2), System.Globalization.NumberStyles.HexNumber, null, out value);
            }
            return int.TryParse(t, out value);
        }

        private static List<string> Tokenize(string input)
        {
            List<string> list = new List<string>();
            StringBuilder sb = new StringBuilder();
            bool inQuotes = false;

            for (int i = 0; i < input.Length; i++)
            {
                char c = input[i];
                if (c == '"')
                {
                    inQuotes = !inQuotes;
                }
                else if (char.IsWhiteSpace(c) && !inQuotes)
                {
                    if (sb.Length > 0)
                    {
                        list.Add(sb.ToString());
                        sb.Length = 0;
                    }
                }
                else
                {
                    sb.Append(c);
                }
            }
            if (sb.Length > 0) list.Add(sb.ToString());
            return list;
        }

        private static string BuildHelpText()
        {
            return
                "Comandos da Wemu Super Native Shell (WSNS):\r\n" +
                "  cpu                      -> Mostra estado do CPU emulado (IP, Cycles, IRQ, Mode)\r\n" +
                "  mem [addr] [len]         -> Le bytes em hexadecimal da RAM emulada\r\n" +
                "  poke <addr> <texto>      -> Escreve bytes ASCII na RAM emulada\r\n" +
                "  irq <hex> [detalhe]      -> Dispara uma interrupcao emulada na IVT\r\n" +
                "  find <padrao> [pasta]    -> Procura ficheiros no computador real (ex: find *.wsns)\r\n" +
                "  run <ficheiro.wsns> [args] -> Procura no PC real (ou VFS) e executa script .wsns\r\n" +
                "  autorun                  -> Procura e executa \\wsns\\etc\\autorun.config\r\n" +
                "  cat <ficheiro>           -> Le ficheiro do computador real ou do VFS\r\n" +
                "  ls [dir] | cd <dir>      -> Navega e lista o VFS emulado\r\n" +
                "  mkdir | write | rm       -> Operacoes de diretorios e ficheiros no VFS\r\n" +
                "  env [NOME=VALOR]         -> Consulta ou define variaveis de ambiente WSNS\r\n" +
                "  alias [n=cmd]            -> Lista ou cria aliases\r\n" +
                "  ps | spawn <nome>        -> Lista ou cria tarefas emuladas\r\n" +
                "  hostexec <exe> [arg]     -> Executa binario nativo do Windows e captura saida\r\n" +
                "  history | clear | reboot | halt -> Controlo da sessao WSNS";
        }
    }

    // -------------------------------------------------------------------------
    // 4. Janela Grafica com Botao "Iniciar Wemu" + Terminal WSNS Embutido
    // -------------------------------------------------------------------------
    internal sealed class WemuMainForm : Form
    {
        private readonly WemuSuperNativeShell _wsns;
        private Button _btnStartWemu;
        private Button _btnResetWemu;
        private Label _lblStatus;
        private RichTextBox _rtbConsole;
        private TextBox _txtInput;
        private Button _btnSend;

        public WemuMainForm()
        {
            _wsns = new WemuSuperNativeShell();
            InitializeUi();
        }

        private void InitializeUi()
        {
            Text = "WEMU — Wemu Super Native Shell (WSNS) Emulator";
            Size = new Size(920, 600);
            MinimumSize = new Size(760, 480);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(18, 20, 24);
            ForeColor = Color.Gainsboro;

            Panel topBar = new Panel();
            topBar.Dock = DockStyle.Top;
            topBar.Height = 52;
            topBar.BackColor = Color.FromArgb(28, 32, 38);
            topBar.Padding = new Padding(10, 10, 10, 10);

            _btnStartWemu = new Button();
            _btnStartWemu.Text = "Iniciar Wemu (WSNS)";
            _btnStartWemu.Width = 175;
            _btnStartWemu.Height = 32;
            _btnStartWemu.Location = new Point(12, 10);
            _btnStartWemu.BackColor = Color.FromArgb(0, 145, 95);
            _btnStartWemu.ForeColor = Color.White;
            _btnStartWemu.FlatStyle = FlatStyle.Flat;
            _btnStartWemu.Click += OnStartWemuClick;

            _btnResetWemu = new Button();
            _btnResetWemu.Text = "Reboot WSNS";
            _btnResetWemu.Width = 115;
            _btnResetWemu.Height = 32;
            _btnResetWemu.Location = new Point(197, 10);
            _btnResetWemu.BackColor = Color.FromArgb(55, 62, 72);
            _btnResetWemu.ForeColor = Color.White;
            _btnResetWemu.FlatStyle = FlatStyle.Flat;
            _btnResetWemu.Click += OnResetWemuClick;

            _lblStatus = new Label();
            _lblStatus.Text = "Estado: Pronto (clica em 'Iniciar Wemu (WSNS)')";
            _lblStatus.Location = new Point(326, 17);
            _lblStatus.AutoSize = true;
            _lblStatus.ForeColor = Color.FromArgb(130, 220, 170);

            topBar.Controls.Add(_btnStartWemu);
            topBar.Controls.Add(_btnResetWemu);
            topBar.Controls.Add(_lblStatus);

            Panel bottomBar = new Panel();
            bottomBar.Dock = DockStyle.Bottom;
            bottomBar.Height = 42;
            bottomBar.BackColor = Color.FromArgb(28, 32, 38);
            bottomBar.Padding = new Padding(8);

            _txtInput = new TextBox();
            _txtInput.Dock = DockStyle.Fill;
            _txtInput.BackColor = Color.FromArgb(12, 14, 17);
            _txtInput.ForeColor = Color.FromArgb(80, 250, 140);
            _txtInput.Font = new Font("Consolas", 11F);
            _txtInput.Enabled = false;
            _txtInput.KeyDown += OnInputKeyDown;

            _btnSend = new Button();
            _btnSend.Text = "Executar";
            _btnSend.Dock = DockStyle.Right;
            _btnSend.Width = 95;
            _btnSend.BackColor = Color.FromArgb(45, 95, 165);
            _btnSend.ForeColor = Color.White;
            _btnSend.FlatStyle = FlatStyle.Flat;
            _btnSend.Enabled = false;
            _btnSend.Click += OnSendClick;

            bottomBar.Controls.Add(_txtInput);
            bottomBar.Controls.Add(_btnSend);

            _rtbConsole = new RichTextBox();
            _rtbConsole.Dock = DockStyle.Fill;
            _rtbConsole.ReadOnly = true;
            _rtbConsole.BackColor = Color.FromArgb(10, 12, 15);
            _rtbConsole.ForeColor = Color.FromArgb(215, 225, 235);
            _rtbConsole.Font = new Font("Consolas", 10.5F);
            _rtbConsole.BorderStyle = BorderStyle.None;
            _rtbConsole.Text = "WEMU — Wemu Super Native Shell (WSNS)\r\nClica em 'Iniciar Wemu (WSNS)' para arrancar o ambiente emulado.\r\n";

            Controls.Add(_rtbConsole);
            Controls.Add(bottomBar);
            Controls.Add(topBar);
        }

        private void OnStartWemuClick(object sender, EventArgs e)
        {
            string autorunOut = _wsns.BootEnvironment(true);
            _txtInput.Enabled = true;
            _btnSend.Enabled = true;
            _lblStatus.Text = "Estado: WSNS Emulada Ativa";

            _rtbConsole.Clear();
            AppendLine("=================================================================");
            AppendLine("   WEMU SUPER NATIVE SHELL (WSNS) — AMBIENTE EMULADO INICIADO");
            AppendLine("=================================================================");

            string motd;
            string err;
            if (_wsns.Vfs.ReadFile("/wsns/etc/motd.txt", out motd, out err))
            {
                AppendLine(motd);
            }
            AppendLine("Escreve 'help' e prime Enter.");
            AppendLine("");

            if (autorunOut == "__CLEAR__")
            {
                _rtbConsole.Clear();
            }
            else if (!string.IsNullOrEmpty(autorunOut))
            {
                AppendLine(autorunOut);
                AppendLine("");
            }

            AppendPrompt();
            _txtInput.Focus();
        }

        private void OnResetWemuClick(object sender, EventArgs e)
        {
            if (!_txtInput.Enabled) return;
            string outReboot = _wsns.ExecutePipeline("reboot");
            if (outReboot == "__CLEAR__")
            {
                _rtbConsole.Clear();
            }
            else
            {
                AppendLine(outReboot);
            }
            AppendPrompt();
            _txtInput.Focus();
        }

        private void OnInputKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                SubmitCurrentLine();
            }
        }

        private void OnSendClick(object sender, EventArgs e)
        {
            SubmitCurrentLine();
        }

        private void SubmitCurrentLine()
        {
            if (!_txtInput.Enabled) return;
            string cmdLine = _txtInput.Text;
            _txtInput.Clear();

            AppendLine(cmdLine);
            string result = _wsns.ExecutePipeline(cmdLine);

            if (result == "__CLEAR__")
            {
                _rtbConsole.Clear();
            }
            else if (!string.IsNullOrEmpty(result))
            {
                AppendLine(result);
            }

            AppendPrompt();
            _txtInput.Focus();
        }

        private void AppendLine(string text)
        {
            _rtbConsole.AppendText(text + Environment.NewLine);
            _rtbConsole.ScrollToCaret();
        }

        private void AppendPrompt()
        {
            _rtbConsole.AppendText(_wsns.Prompt);
            _rtbConsole.ScrollToCaret();
        }
    }

    internal static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            if (args != null && args.Length > 0 && args[0].Equals("--cli", StringComparison.OrdinalIgnoreCase))
            {
                RunCliMode();
                return;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new WemuMainForm());
        }

        private static void RunCliMode()
        {
            WemuSuperNativeShell shell = new WemuSuperNativeShell();
            Console.Title = "Wemu Super Native Shell (WSNS) - CLI";
            Console.WriteLine("Wemu Super Native Shell (WSNS) iniciada em modo CLI. Escreve 'help' ou 'exit'.");

            string cliAutorun = shell.RunAutorunConfig();
            if (cliAutorun == "__CLEAR__") Console.Clear();
            else if (!string.IsNullOrEmpty(cliAutorun)) Console.WriteLine(cliAutorun);

            while (true)
            {
                Console.Write(shell.Prompt);
                string line = Console.ReadLine();
                if (line == null) break;
                if (line.Trim().Equals("exit", StringComparison.OrdinalIgnoreCase)) break;

                string outStr = shell.ExecutePipeline(line);
                if (outStr == "__CLEAR__")
                {
                    Console.Clear();
                }
                else if (!string.IsNullOrEmpty(outStr))
                {
                    Console.WriteLine(outStr);
                }
            }
        }
    }
}