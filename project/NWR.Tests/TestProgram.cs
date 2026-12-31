using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;

namespace NWR.Tests
{
    public static class TestProgram
    {
        public static int Main(string[] args)
        {
            if (args.Length == 1 && args[0] == "--sdl-lifetime") {
                return SdlLifetimeProbe.Run();
            }

            bool listFixtures = args.Length == 1 && args[0] == "--list-fixtures";
            HashSet<string> fixtures = null;
            if (args.Length > 0 && args[0] == "--fixtures") {
                if (args.Length == 1) {
                    Console.Error.WriteLine("Expected one or more fixture class names");
                    return 2;
                }
                fixtures = new HashSet<string>(new ArraySegment<string>(args, 1, args.Length - 1));
            } else if (args.Length > 0 && !listFixtures) {
                int scenarioResult = ScenarioRunner.Run(args);
                if (scenarioResult >= 0) {
                    return scenarioResult;
                }
            }

            int failures = 0;
            foreach (Type type in Assembly.GetExecutingAssembly().GetTypes()) {
                if (type.GetCustomAttributes(typeof(TestFixtureAttribute), false).Length == 0) {
                    continue;
                }
                if (listFixtures) {
                    Console.WriteLine(type.Name);
                    continue;
                }
                if (fixtures != null && !fixtures.Contains(type.Name)) {
                    continue;
                }
                object instance;
                try {
                    instance = Activator.CreateInstance(type);
                } catch (Exception ex) {
                    Console.WriteLine("FAIL fixture " + type.Name + ": " + ex);
                    failures++;
                    continue;
                }

                foreach (MethodInfo method in type.GetMethods()) {
                    if (method.GetCustomAttributes(typeof(TestAttribute), false).Length == 0) {
                        continue;
                    }
                    if (fixtures != null) {
                        fixtures.Remove(type.Name);
                    }
                    try {
                        method.Invoke(instance, null);
                        Console.WriteLine("OK  " + type.Name + "." + method.Name);
                    } catch (TargetInvocationException tie) {
                        Exception inner = tie.InnerException ?? tie;
                        Console.WriteLine("FAIL " + type.Name + "." + method.Name + ": " + inner);
                        failures++;
                    } catch (Exception ex) {
                        Console.WriteLine("FAIL " + type.Name + "." + method.Name + ": " + ex);
                        failures++;
                    }
                }
            }

            if (listFixtures) {
                return 0;
            }
            if (fixtures != null && fixtures.Count > 0) {
                Console.Error.WriteLine("No tests found for: " + string.Join(", ", fixtures));
                return 2;
            }
            if (failures == 0) {
                Console.WriteLine("NWR.Tests: all passed");
                return 0;
            }
            Console.WriteLine("NWR.Tests: " + failures + " failure(s)");
            return 1;
        }
    }
}
