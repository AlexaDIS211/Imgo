using System;
using System.Diagnostics;
using System.IO;

namespace Imgo.Services;

public static class AppLogger
{
    private static readonly string LogDirectory;
    private static readonly string LogFilePath;
    private static readonly object LockObj = new();

    static AppLogger()
    {
        LogDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Imgo", "Logs");
        LogFilePath = Path.Combine(LogDirectory, "app.log");
        
        try
        {
            if (!Directory.Exists(LogDirectory))
            {
                Directory.CreateDirectory(LogDirectory);
            }
        }
        catch (Exception ex)
        {
            Trace.WriteLine($"Failed to create log directory: {ex.Message}");
        }
    }

    public static void Info(string message)
    {
        Log("INFO", message);
    }

    public static void Error(string message, Exception? ex = null)
    {
        if (ex != null)
        {
            Log("ERROR", $"{message} | Exception: {ex.Message}\n{ex.StackTrace}");
        }
        else
        {
            Log("ERROR", message);
        }
    }

    private static void Log(string level, string message)
    {
        try
        {
            lock (LockObj)
            {
                var timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff");
                var logEntry = $"[{timestamp}] [{level}] {message}{Environment.NewLine}";
                File.AppendAllText(LogFilePath, logEntry);
                Trace.WriteLine(logEntry.TrimEnd());
            }
        }
        catch
        {
            // Ignore logging errors to prevent crashing the app
        }
    }

    public static string GetLogFilePath() => LogFilePath;
}
