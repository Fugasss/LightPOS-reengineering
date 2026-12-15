//
// Copyright (c) NickAc. All rights reserved.
// Licensed under the MIT License. See LICENSE file in the project root for full license information.
//

using System.IO;
using FluentNHibernate.Cfg;
using FluentNHibernate.Cfg.Db;
using NHibernate;
using NHibernate.Cfg;
using NHibernate.Tool.hbm2ddl;
using NickAc.LightPOS.Backend.Mapping.Other;

namespace NickAc.LightPOS.Backend.Data
{
    public class DataFactory
    {
        private readonly FileInfo _dbFile;
        private readonly bool _overwriteExisting;

        public DataFactory(FileInfo file, bool overwriteExisting)
        {
            _dbFile = file;
            _overwriteExisting = overwriteExisting;
        }

        public void Create()
        {
            if (_dbFile.Exists) return;
            var df = new DataFactory(_dbFile, true);
            using (var sf = df.CreateSessionFactory())
            {
                sf.Close();
            }
        }

        public ISessionFactory CreateSessionFactory()
        {
            return GetConfiguration()
                .BuildSessionFactory();
        }

        // The configuration is built from the mappings on every start. It used to be cached in
        // nh.config with BinaryFormatter, which trusted any file in the working directory (S1).
        private FluentConfiguration GetConfiguration()
        {
            return Fluently.Configure()
                .Database(
                    SQLiteConfiguration.Standard
                        .UsingFile(_dbFile.FullName)
                )
                .Mappings(m => m.FluentMappings.AddFromAssemblyOf<DataFactory>()
                    .Conventions.Add(new ReferenceConvention()))
                .ExposeConfiguration(BuildSchema);
        }

        private void BuildSchema(Configuration config)
        {
            if (!_overwriteExisting) return;
            if (_dbFile.Exists) _dbFile.Delete();

            var se = new SchemaExport(config);
            se.Execute(false, true, false);
        }
    }
}
