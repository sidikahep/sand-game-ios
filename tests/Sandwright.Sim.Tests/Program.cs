using System;
using Sandwright.Tests;

namespace Sandwright.Sim.Tests
{
    static class Program
    {
        static int Main()
        {
            try
            {
                Checks.RunAll();
                Console.WriteLine("Sandwright sim checks passed");
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
                return 1;
            }
        }
    }
}
