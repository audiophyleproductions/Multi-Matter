using System.Globalization;
using System.Text;
using System.Text.Json;

namespace MultiMatter.Pro.Core;

public sealed record SavedReports(string JsonPath, string StageCsvPath, string FileCsvPath);

/// <summary>
/// Writes local diagnostic/reporting artifacts after a batch. Uses a unique job ID,
/// temporary files and same-directory rename so a failed write cannot replace an
/// earlier report. File CSV contains only relative paths, not source absolute paths.
/// </summary>
public static class JobReportWriter
{
    public static SavedReports Save(BatchResult batch, string directory)
    {
        ArgumentNullException.ThrowIfNull(batch);
        Directory.CreateDirectory(directory);
        var prefix = Path.Combine(directory,
            batch.Started.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) +
            "-" + batch.JobId.ToString("N"));
        var json = prefix + ".json";
        var stages = prefix + "-stages.csv";
        var files = prefix + "-files.csv";
        WriteAtomic(json, JsonSerializer.Serialize(batch,
            new JsonSerializerOptions { WriteIndented = true }));
        var stageLines = new List<string>
        {
            "JobId,Drive,DriveSuccess,Ejected,Stage,StageSuccess,Bytes,Files,Seconds,Description,Error"
        };
        foreach (var drive in batch.Drives)
        foreach (var stage in drive.Stages)
            stageLines.Add(Row(batch.JobId.ToString("D"), drive.DriveLetter,
                drive.Success.ToString(), drive.Ejected.ToString(), stage.Stage.ToString(),
                stage.Success.ToString(), stage.BytesProcessed.ToString(CultureInfo.InvariantCulture),
                stage.FilesProcessed.ToString(CultureInfo.InvariantCulture),
                stage.DurationSeconds.ToString("F3", CultureInfo.InvariantCulture),
                stage.Description, drive.Error ?? ""));
        WriteAtomic(stages, string.Join("\r\n", stageLines) + "\r\n");
        var fileLines = new List<string> { "JobId,Drive,Stage,RelativePath,Bytes,SHA256,Success,Detail" };
        foreach (var drive in batch.Drives)
        foreach (var item in drive.Files ?? [])
            fileLines.Add(Row(batch.JobId.ToString("D"), drive.DriveLetter,
                item.Stage.ToString(), item.RelativePath,
                item.Bytes.ToString(CultureInfo.InvariantCulture), item.Sha256,
                item.Success.ToString(), item.Detail));
        WriteAtomic(files, string.Join("\r\n", fileLines) + "\r\n");
        return new SavedReports(json, stages, files);
    }

    private static string Row(params string[] cells) => string.Join(",", cells.Select(Csv));
    private static string Csv(string cell)
    {
        // Spreadsheet formula injection: treat source-controlled names as text.
        // Prefix all cells that would be interpreted as formulas by Excel.
        if (cell.Length > 0 && "=+-@".Contains(cell[0])) cell = "'" + cell;
        if (cell.IndexOfAny([',', '"', '\r', '\n']) < 0) return cell;
        return '"' + cell.Replace("\"", "\"\"") + '"';
    }

    private static void WriteAtomic(string path, string content)
    {
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".partial";
        try
        {
            // UTF-8 BOM on CSV helps Excel preserve Unicode source file names.
            File.WriteAllText(temporary, content, new UTF8Encoding(
                path.EndsWith(".csv", StringComparison.OrdinalIgnoreCase)));
            File.Move(temporary, path); // unique job IDs: never overwrite an old report
        }
        finally
        {
            try { if (File.Exists(temporary)) File.Delete(temporary); } catch { }
        }
    }
}
