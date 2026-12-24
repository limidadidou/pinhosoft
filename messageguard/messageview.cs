using System;
using Microsoft.Win32;
public class MessageGuard
{
    static void Main()
    {
        Console.WriteLine(@"Limi (R) Windows (R) Pinhosoft MessageView Version 10.0.10011.16384
Copyright (C) Limi pinhosoft Corporation.  All rights reserved.");
		try
		{
            using (RegistryKey msgreg = Registry.CurrentUser.OpenSubKey(@"Software\Pinhosoft\messageguard", false))
            {
                Console.WriteLine(msgreg.GetValue("msg"));
            }
        }
		catch (NullReferenceException)
		{
            Console.WriteLine("You have no message yet!!!");
		}
    }
}