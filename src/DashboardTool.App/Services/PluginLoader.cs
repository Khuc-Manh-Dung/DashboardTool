using System.IO;
using System.Reflection;
using DashboardTool.Core.Interfaces;

namespace DashboardTool.App.Services;

/// <summary>
/// Discovers and safely loads ITool implementations from the Plugins directory.
/// </summary>
public sealed class PluginLoader
{
    private readonly IAppLogger _logger;

    public PluginLoader(IAppLogger logger)
    {
        _logger = logger;
    }

    public IReadOnlyList<ITool> LoadPlugins(string pluginsDirectory)
    {
        var tools = new List<ITool>();

        if (!Directory.Exists(pluginsDirectory))
        {
            _logger.Info($"Thư mục Plugins chưa tồn tại: {pluginsDirectory}");
            return tools;
        }

        var candidateDlls = DiscoverCandidateDlls(pluginsDirectory);
        foreach (var dllPath in candidateDlls)
        {
            LoadFromAssemblyFile(dllPath, tools);
        }

        _logger.Info($"Đã nạp thành công {tools.Count} công cụ từ thư mục Plugins.");
        return tools;
    }

    private static IEnumerable<string> DiscoverCandidateDlls(string pluginsDirectory)
    {
        var candidates = new List<string>();

        // 1. Subdirectories: Plugins/<PluginName>/<PluginName>.dll (or *.deps.json matching)
        foreach (var subDir in Directory.EnumerateDirectories(pluginsDirectory))
        {
            var folderName = Path.GetFileName(subDir);
            var primaryDll = Path.Combine(subDir, $"{folderName}.dll");
            if (File.Exists(primaryDll))
            {
                candidates.Add(primaryDll);
                continue;
            }

            var depsFile = Directory.EnumerateFiles(subDir, "*.deps.json").FirstOrDefault();
            if (depsFile is not null)
            {
                var baseName = Path.GetFileName(depsFile)[..^".deps.json".Length];
                var matchingDll = Path.Combine(subDir, $"{baseName}.dll");
                if (File.Exists(matchingDll))
                {
                    candidates.Add(matchingDll);
                    continue;
                }
            }

            foreach (var dll in Directory.EnumerateFiles(subDir, "*.dll"))
            {
                if (!IsIgnoredAssemblyName(Path.GetFileName(dll)))
                {
                    candidates.Add(dll);
                }
            }
        }

        // 2. Top-level DLLs directly in Plugins/
        foreach (var dll in Directory.EnumerateFiles(pluginsDirectory, "*.dll"))
        {
            if (!IsIgnoredAssemblyName(Path.GetFileName(dll)))
            {
                candidates.Add(dll);
            }
        }

        return candidates.Distinct(StringComparer.OrdinalIgnoreCase);
    }

    private static bool IsIgnoredAssemblyName(string fileName)
    {
        return fileName.Equals("DashboardTool.Core.dll", StringComparison.OrdinalIgnoreCase);
    }

    private void LoadFromAssemblyFile(string dllPath, List<ITool> tools)
    {
        try
        {
            var fullPath = Path.GetFullPath(dllPath);
            var loadContext = new PluginLoadContext(fullPath);
            var assembly = loadContext.LoadFromAssemblyPath(fullPath);

            var toolTypes = GetExportedTypesSafe(assembly)
                .Where(t => !t.IsAbstract && !t.IsInterface && typeof(ITool).IsAssignableFrom(t));

            foreach (var type in toolTypes)
            {
                try
                {
                    if (Activator.CreateInstance(type) is ITool tool)
                    {
                        tools.Add(tool);
                        _logger.Info($"Đã nạp plugin: {tool.Name} ({tool.Id}) từ {Path.GetFileName(dllPath)}");
                    }
                }
                catch (Exception ex)
                {
                    _logger.Error($"Lỗi khởi tạo plugin '{type.FullName}' từ '{dllPath}'. Bỏ qua plugin này.", ex);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.Error($"Không thể nạp assembly plugin '{dllPath}'. Bỏ qua file này.", ex);
        }
    }

    private IEnumerable<Type> GetExportedTypesSafe(Assembly assembly)
    {
        try
        {
            return assembly.GetExportedTypes();
        }
        catch (ReflectionTypeLoadException ex)
        {
            _logger.Warn($"Một số type trong '{assembly.GetName().Name}' không thể nạp đầy đủ: {ex.Message}");
            return ex.Types.Where(t => t is not null)!;
        }
    }
}
