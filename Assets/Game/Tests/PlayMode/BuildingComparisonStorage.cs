using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Core.Storage;
using Core.Storage.Adapters;
using Core.Storage.Internal;

namespace ChainRush.Tests.PlayMode
{
    // minimum seam: the same fresh authored profile for both variants; no reads or writes of user saves.
    internal sealed class BuildingComparisonStorage : ISettingsStore, IDisposable
    {
        static readonly FieldInfo RuntimeField = typeof(StorageService).GetField("_runtime",
            BindingFlags.NonPublic | BindingFlags.Static);
        readonly IStorageRuntime _previous = (IStorageRuntime)RuntimeField.GetValue(null);
        readonly Dictionary<SettingsContext, SettingsEnvelope> _files = new();
        internal IStorageRuntime Runtime { get; private set; }
        internal int BaselineKeys => 0;

        internal void BeginVariant()
        {
            _files.Clear();
            Runtime = new DefaultStorageRuntime(new NullRemoteSettingsSource(), this,
                new BuildingComparisonStorage(), new DefaultsSettingsSource(), new DefaultSettingsValueCodec());
        }

        public void Dispose() => StorageService.InstallRuntime(_previous);

        static SettingsEnvelope Copy(SettingsEnvelope source) => new()
        {
            SchemaVersion = source.SchemaVersion,
            Records = source.Records.ConvertAll(record => record.Clone())
        };

        public ValueTask<SettingsEnvelope> ReadAllAsync(SettingsContext context, CancellationToken token) =>
            new(_files.TryGetValue(context, out var file) ? Copy(file) : new SettingsEnvelope());

        public ValueTask WriteAllAsync(SettingsEnvelope file, SettingsContext context, CancellationToken token)
        {
            _files[context] = Copy(file);
            return default;
        }

        public ValueTask<SettingsRecord> TryReadAsync(SettingsKey key, SettingsContext context, CancellationToken token) =>
            new(_files.TryGetValue(context, out var file) ? file.Records.Find(r => r.Key.Equals(key))?.Clone() : null);

        public ValueTask WriteAsync(SettingsRecord record, SettingsContext context, CancellationToken token)
        {
            if (!_files.TryGetValue(context, out var file)) _files[context] = file = new SettingsEnvelope();
            file.Records.RemoveAll(r => r.Key.Equals(record.Key));
            file.Records.Add(record.Clone());
            return default;
        }

        public ValueTask<bool> RemoveAsync(SettingsKey key, SettingsContext context, CancellationToken token) =>
            new(_files.TryGetValue(context, out var file) && file.Records.RemoveAll(r => r.Key.Equals(key)) != 0);
    }
}
