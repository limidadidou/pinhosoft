using System;
using Microsoft.Win32;
public class Oppened
{
    static void Main()
    {
        Console.WriteLine(@"Limi (R) Windows (R) Pinhosoft GetTimes Version 10.0.10011.16384
Copyright (C) Limi pinhosoft Corporation.  All rights reserved.");
        try
        {
            using (RegistryKey oppenedreg = Registry.CurrentUser.OpenSubKey(@"Software\Pinhosoft\oppened", false))
            {
                Console.WriteLine(oppenedreg.GetValue("Times"));
            }
        }
        catch (NullReferenceException)
        {

            Console.WriteLine("Oh no, times doesent exist, you need to open first oppened");
        }
    }
}