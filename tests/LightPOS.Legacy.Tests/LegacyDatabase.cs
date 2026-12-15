using System;
using System.Data.SQLite;
using System.Globalization;
using System.IO;
using NickAc.LightPOS.Backend.Data;

[assembly: Xunit.v3.Parallelization(Mode = Xunit.Sdk.ParallelMode.None)]

namespace LightPOS.Legacy.Tests
{
    /// <summary>
    /// A fresh legacy database in its own temporary folder.
    /// </summary>
    /// <remarks>
    /// The legacy backend keeps its session factory in static properties and works relative to
    /// the current directory. Each instance therefore switches the current directory to its own
    /// folder and resets the static state, and the tests run one after another.
    /// </remarks>
    public sealed class LegacyDatabase : IDisposable
    {
        private readonly string _previousDirectory;

        public LegacyDatabase()
        {
            Folder = Path.Combine(Path.GetTempPath(), "lightpos-legacy-tests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Folder);
            _previousDirectory = Environment.CurrentDirectory;
            Environment.CurrentDirectory = Folder;

            DataManager.DataFactory = null;
            DataManager.SessionFactory = null;
            DataManager.Initialize(new FileInfo(DatabasePath));
        }

        public string Folder { get; }

        public string DatabasePath => Path.Combine(Folder, "POS.db");

        /// <summary>Runs a scalar query against the database file, outside NHibernate.</summary>
        public long Scalar(string sql)
        {
            using (var connection = new SQLiteConnection("Data Source=" + DatabasePath))
            using (var command = new SQLiteCommand(sql, connection))
            {
                connection.Open();
                var value = command.ExecuteScalar();
                return value == null || value is DBNull ? -1 : Convert.ToInt64(value, CultureInfo.InvariantCulture);
            }
        }

        public void Dispose()
        {
            DataManager.SessionFactory?.Dispose();
            DataManager.SessionFactory = null;
            DataManager.DataFactory = null;
            Environment.CurrentDirectory = _previousDirectory;
            SQLiteConnection.ClearAllPools();
            try
            {
                Directory.Delete(Folder, true);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // A file still held by the SQLite driver, or an assembly loaded by a test, must not
                // fail the test; the folder is under the temporary directory and unique to it.
            }
        }
    }
}
