using cysirt.foundation;

using PeNet;

namespace cysirt.kraken.core
{
    internal class CyDataCollectorPortableExecutable
    {
        /// <returns>Null if the file does not exist or is no portable executable.</returns>
        public static ICyDataPortableExecutable? Collect(string fileName, ICyCoreConfiguration coreConfiguration)
        {
            try
            {
                if (File.Exists(fileName))
                {
                    using var file = CyFileForensic.OpenRead(fileName);

                    if (PeFile.TryParse(file, out var peFile) && peFile != null)
                    {
                        var resultData = new CyDataPortableExecutable
                        {
                            BinaryType = GetBinaryType(peFile),
                            ModuleType = GetModuleType(peFile),
                            ImportHash = peFile.ImpHash
                        };

                        if ((coreConfiguration.DataOptions & ICyCoreConfiguration.DataOption.PortableExecutableFunctionExport) != 0)
                        {
                            resultData.ExportedFunctions = GetFunctionExport(peFile);
                        }

                        if ((coreConfiguration.DataOptions & ICyCoreConfiguration.DataOption.PortableExecutableFunctionImport) != 0)
                        {
                            resultData.ImportedFunctions = GetFunctionImport(peFile);
                        }

                        return resultData;
                    }
                    else
                    {
                        CyLog.Warning($"File \"{fileName}\" is not a portable executable");
                    }
                }
                else
                {
                    CyLog.Warning($"File \"{fileName}\" does not exist");
                }
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                CyLog.Warning($"Collection of portable executable data for file \"{fileName}\" failed (reason: \"{e.ToMessage()}\")");
            }

            return null;
        }

        private static string? GetBinaryType(PeFile peFile)
        {
            // .NET first: .NET assemblies are also 32 bit (AnyCPU) or 64 bit portable executables
            if (peFile.IsDotNet)
            {
                return ".Net";
            }

            if (peFile.Is32Bit)
            {
                return "x86";
            }

            if (peFile.Is64Bit)
            {
                return "x64";
            }

            return null;
        }

        private static ICyDataPortableExecutableFunctionExport[]? GetFunctionExport(PeFile peFile)
        {
            var exportedFunctions = peFile.ExportedFunctions;

            if (exportedFunctions != null)
            {
                var resultCollection = new List<ICyDataPortableExecutableFunctionExport>();

                foreach (var item in exportedFunctions)
                {
                    try
                    {
                        var resultData = new CyDataPortableExecutableFunctionExport()
                        {
                            ForwardName = item.ForwardName,
                            Name = item.Name,
                            Ordinal = item.Ordinal
                        };

                        resultCollection.Add(resultData);
                    }
                    catch (Exception e) when (e is not OperationCanceledException)
                    {
                        CyLog.Warning($"Collection of exported function data failed (reason: \"{e.ToMessage()}\")");

                        continue;
                    }
                }

                return resultCollection.Count > 0 ? [.. resultCollection] : null;
            }

            return null;
        }

        private static ICyDataPortableExecutableFunctionImport[]? GetFunctionImport(PeFile peFile)
        {
            var importedFunctions = peFile.ImportedFunctions;

            if (importedFunctions != null)
            {
                var resultCollection = new List<ICyDataPortableExecutableFunctionImport>();

                Dictionary<string, List<string>> cache = [];

                foreach (var item in importedFunctions)
                {
                    if (!cache.TryGetValue(item.DLL, out List<string>? functions))
                    {
                        functions = [];
                        cache.Add(item.DLL, functions);
                    }

                    // Imports by ordinal have no name (used e.g. by malware to hide imports), listed as "#ordinal"
                    functions.Add(item.Name ?? $"#{item.Hint}");
                }

                foreach (var item in cache)
                {
                    var resultData = new CyDataPortableExecutableFunctionImport()
                    {
                        Module = item.Key,
                        Functions = [.. item.Value]
                    };

                    resultCollection.Add(resultData);
                }

                return resultCollection.Count > 0 ? [.. resultCollection] : null;
            }

            return null;
        }

        private static string? GetModuleType(PeFile peFile)
        {
            if (peFile.IsDll)
            {
                return "Dll";
            }
            else if (peFile.IsDriver)
            {
                return "Driver";
            }
            else if (peFile.IsExe)
            {
                return "Exe";
            }

            return null;
        }
    }
}
