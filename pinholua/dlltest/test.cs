using System;
using System.Runtime.InteropServices;

static class PinhoLua
{
    private const string DllName = "pinholua.dll";

    public const int LUA_OK = 0;
    public const int LUA_MULTRET = -1;

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern IntPtr luaL_newstate();

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern void luaL_openselectedlibs(IntPtr L, int load, int preload);

    public static void luaL_openlibs(IntPtr L)
    {
        luaL_openselectedlibs(L, ~0, 0);
    }
    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern void lua_close(IntPtr L);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
    public static extern int luaL_loadstring(IntPtr L, string chunk);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern int lua_pcallk(
        IntPtr L,
        int nargs,
        int nresults,
        int errfunc,
        IntPtr ctx,
        IntPtr k);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern IntPtr lua_tolstring(IntPtr L, int index, out UIntPtr len);

    [DllImport(DllName, CallingConvention = CallingConvention.Cdecl)]
    public static extern void lua_settop(IntPtr L, int index);

    public static int DoString(IntPtr L, string code)
    {
        int status = luaL_loadstring(L, code);
        if (status != LUA_OK)
            return status;

        return lua_pcallk(L, 0, LUA_MULTRET, 0, IntPtr.Zero, IntPtr.Zero);
    }

    public static string GetString(IntPtr L, int index)
    {
        UIntPtr len;
        IntPtr ptr = lua_tolstring(L, index, out len);
        if (ptr == IntPtr.Zero)
            return null;

        return Marshal.PtrToStringAnsi(ptr, (int)len.ToUInt32());
    }

    public static void Pop(IntPtr L, int count)
    {
        lua_settop(L, -count - 1);
    }
}

class Program
{
    static void Main()
    {
        IntPtr L = PinhoLua.luaL_newstate();
        if (L == IntPtr.Zero)
        {
            Console.WriteLine("Nao foi possivel criar o estado do PinhoLua.");
            return;
        }

        try
        {
            PinhoLua.luaL_openlibs(L);

            string script =
                "print(natal.mensagem(\"Pinhosoft\"))\n" +
                "natal.arvore(5)\n";

            int status = PinhoLua.DoString(L, script);
            if (status != PinhoLua.LUA_OK)
            {
                string erro = PinhoLua.GetString(L, -1);
                if (erro == null) erro = "Erro desconhecido";
                Console.WriteLine("Erro em Lua: " + erro);
                PinhoLua.Pop(L, 1);
            }
        }
        finally
        {
            PinhoLua.lua_close(L);
        }
    }
}