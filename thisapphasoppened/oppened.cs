using System;
using Microsoft.Win32;
public class Oppened
{
    static void Main()
    {
        Console.WriteLine(@"Limi (R) Windows (R) Pinhosoft Oppened Version 10.0.10011.16384
Copyright (C) Limi pinhosoft Corporation.  All rights reserved.");
        using (RegistryKey oppenedreg = Registry.CurrentUser.CreateSubKey(@"Software\Pinhosoft\oppened", true))
        {
            oppenedreg.SetValue("Times", Convert.ToInt32(oppenedreg.GetValue("Times")) + 1);
        }
    }
}