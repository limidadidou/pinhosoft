using System;
using Microsoft.Win32;
public class MessageGuard
{
    static void Main()
    {
        Console.WriteLine(@"Limi (R) Windows (R) Pinhosoft MessageGuard Version 10.0.10011.16384
Copyright (C) Limi pinhosoft Corporation.  All rights reserved.");
        Console.Write("Message: ");
        string msg=Console.ReadLine();
        using (RegistryKey msgreg = Registry.CurrentUser.CreateSubKey(@"Software\Pinhosoft\messageguard"))
        {
            msgreg.SetValue("msg", msg);
        }
    }
}