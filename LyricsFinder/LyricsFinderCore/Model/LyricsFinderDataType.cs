// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Xml;
using System.Xml.Serialization;

using MediaCenter.LyricsFinder.Model.Helpers;
using MediaCenter.LyricsFinder.Model.LyricServices;
using MediaCenter.SharedComponents;


namespace MediaCenter.LyricsFinder.Model
{

    /// <summary>
    /// Contains the LyricsFinder data to be saved and loaded.
    /// </summary>
    [ComVisible(false)]
    [Serializable]
    [XmlRoot(ElementName = "LyricsFinderData")] // Namespace = "https://github.com/hardolf/JRiver.MediaCenter"
    public class LyricsFinderDataType
    {

        private Version _dataVersion;

        // Instantiate a Singleton of the Semaphore with a value of 1. 
        // This means that only 1 thread can be granted access at a time. 
        // Source: https://blog.cdemi.io/async-waiting-inside-c-sharp-locks/
        private static readonly SemaphoreSlim _semaphoreSlim = new SemaphoreSlim(1, 1);


        /// <summary>
        /// Gets the data file path.
        /// </summary>
        /// <value>
        /// The data file path.
        /// </value>
        [XmlIgnore]
        public string DataFilePath { get; set; }

        /// <summary>
        /// Gets or sets the data version.
        /// </summary>
        /// <value>
        /// The data version.
        /// </value>
        [XmlIgnore]
        public Version DataVersion { get => _dataVersion; set => _dataVersion = value; }

        /// <summary>
        /// Gets or sets the data version text.
        /// </summary>
        /// <value>
        /// The data version text.
        /// </value>
        [XmlElement(ElementName = "DataVersion")]
        public string DataVersionText
        {
            get { return _dataVersion?.ToString() ?? new Version().ToString(); }
            set { _dataVersion = (value.IsNullOrEmptyTrimmed()) ? new Version() : Version.Parse(value); }
        }

        /// <summary>
        /// Gets or sets the main data.
        /// </summary>
        /// <value>
        /// The main data.
        /// </value>
        [XmlElement]
        public MainDataType MainData { get; set; }

        /// <summary>
        /// Gets the active services.
        /// </summary>
        /// <value>
        /// The services that are implemented, active and not suspended for this session.
        /// </value>
        [XmlIgnore]
        public virtual List<AbstractLyricService> ActiveLyricServices
        {
            get
            {
                return LyricServices.Where(s => s.IsImplemented && s.IsActive && !s.IsSuspended).ToList();
            }
        }

        /// <summary>
        /// Gets or sets the initial XML of the serialized <see cref="LyricsFinderDataType"/> object.
        /// </summary>
        /// <value>
        /// The initial XML.
        /// </value>
        [XmlIgnore]
        protected string InitialXml { get; set; }

        /// <summary>
        /// Gets a value indicating whether this instance data is changed.
        /// </summary>
        /// <value>
        ///   <c>true</c> if this instance data is changed; otherwise, <c>false</c>.
        /// </value>
        [XmlIgnore]
        public bool IsChanged
        {
            get
            {
                var currentXml = Serialize.XmlSerializeToString(this, XmlKnownTypes.ToArray());
                var ret = !currentXml.Equals(InitialXml, StringComparison.InvariantCulture);

                return ret;
            }
        }

        /// <summary>
        /// Gets a value indicating whether this instance is save ok.
        /// </summary>
        /// <value>
        ///   <c>true</c> if it is OK to save; otherwise, <c>false</c>.
        /// </value>
        [XmlIgnore]
        public bool IsSaveOk { get; set; }

        /// <summary>
        /// Gets or sets the service list.
        /// </summary>
        /// <value>
        /// The services.
        /// </value>
        [XmlArray("LyricServices"), XmlArrayItem("LyricService")]
        public List<AbstractLyricService> LyricServices { get; private set; }

        /// <summary>
        /// Gets or sets the XML known types.
        /// </summary>
        /// <value>
        /// The XML known types.
        /// </value>
        [XmlIgnore]
        public static List<Type> XmlKnownTypes { get; } = new List<Type>();

        /// <summary>
        /// Gets the lyric service types that <see cref="Load"/> left out of the data file, because this version does not include them.
        /// </summary>
        /// <value>
        /// The <c>xsi:type</c> names, e.g. "ApiseedsService"; empty if none.
        /// </value>
        [XmlIgnore]
        public IList<string> RemovedLyricServiceTypes { get; private set; } = new List<string>();


        /// <summary>
        /// Initializes a new instance of the <see cref="LyricsFinderDataType"/> class.
        /// </summary>
        public LyricsFinderDataType()
        {
            IsSaveOk = true;
            LyricServices = new List<AbstractLyricService>();
            MainData = new MainDataType();
        }


        /// <summary>
        /// Initializes a new instance of the <see cref="LyricsFinderDataType" /> class.
        /// </summary>
        /// <param name="dataFilePath">The saved data file path.</param>
        public LyricsFinderDataType(string dataFilePath)
            : this()
        {
            DataFilePath = SharedComponents.Utility.ExpandPath(dataFilePath);
        }


        /// <summary>
        /// Gets the lyric service by name.
        /// </summary>
        /// <param name="serviceName">Name of the service.</param>
        /// <returns><see cref="AbstractLyricService"/> descendant object.</returns>
        public AbstractLyricService GetLyricService(string serviceName)
        {
            AbstractLyricService ret = null;

            foreach (var service in LyricServices)
            {
                if (service.Credit.ServiceName.Equals(serviceName, StringComparison.InvariantCultureIgnoreCase))
                {
                    ret = service;
                    break;
                }
            }

            return ret;
        }


        /// <summary>
        /// Gets the lyric service T from the XML data file.
        /// </summary>
        /// <typeparam name="T"></typeparam>
        /// <returns>
        ///   <see cref="AbstractLyricService" /> descendant object.
        /// </returns>
        public static AbstractLyricService GetLyricService<T>() where T : AbstractLyricService, ILyricService
        {
            LyricsFinderCoreConfigurationSectionHandler.Init(Assembly.GetExecutingAssembly());

            var xDataFile = SharedComponents.Utility.ExpandPath(LyricsFinderCoreConfigurationSectionHandler.LocalAppDataFile);
            var xDoc = new XmlDocument() { XmlResolver = null };
            var nodeXml = string.Empty;

            StreamReader sr = null;
            try
            {
                sr = new StreamReader(xDataFile);
                using (var xr = XmlReader.Create(sr, new XmlReaderSettings() { XmlResolver = null }))
                    xDoc.Load(xr);
            }
            finally
            {
                if (sr != null)
                    sr.Dispose();
            }

            var atts = xDoc.DocumentElement.Attributes;
            var serviceNodes = xDoc.GetElementsByTagName("LyricService");
            var knownTypes = new Type[] { typeof(AbstractLyricService), typeof(CreditType) };

            foreach (XmlElement serviceElement in serviceNodes)
            {
                var typeAtt = serviceElement.GetAttributeNode("xsi:type");

                if (typeAtt.Value == typeof(T).Name)
                {
                    // Cheat the serializer by faking/changing the root element name
                    var newServiceElement = xDoc.CreateElement(typeof(T).Name);

                    newServiceElement.InnerXml = serviceElement.InnerXml;
                    newServiceElement.Attributes.Remove(typeAtt);
                    nodeXml += "<?xml version=\"1.0\" encoding=\"utf - 8\"?>";
                    nodeXml += newServiceElement.OuterXml;
                    break;
                }
            }

            var ret = nodeXml.XmlDeserializeFromString<T>(knownTypes: knownTypes);

            ret.LyricsFinderData = new LyricsFinderDataType()
            {
                DataFilePath = xDataFile
            };

            return ret;
        }


        /// <summary>
        /// Loads this instance.
        /// </summary>
        /// <param name="xmlFilePath">The full XML file path.</param>
        /// <returns></returns>
        /// <exception cref="FileNotFoundException">The data file does not exist.</exception>
        /// <remarks>
        /// Lyric services that this version does not include, e.g. Apiseeds that 1.3.x still added, are left out,
        /// as the serializer cannot read the whole file otherwise; see <see cref="RemovedLyricServiceTypes"/>.
        /// </remarks>
        public static LyricsFinderDataType Load(string xmlFilePath)
        {
            xmlFilePath = SharedComponents.Utility.ExpandPath(xmlFilePath);

            if (!File.Exists(xmlFilePath))
                throw new FileNotFoundException($"File not found: \"{xmlFilePath}\"", xmlFilePath);

            string xml;
            using (var reader = new StreamReader(xmlFilePath, true))
                xml = reader.ReadToEnd();

            // Conversion from v1.1 to v1.2
            xml = xml.Replace("<Service ", "<LyricService ").Replace("</Service>", "</LyricService>");

            var knownTypeNames = XmlKnownTypes.Select(t => t.Name);
            xml = xml.RemoveElementsOfUnknownXsiType("LyricService", knownTypeNames, out var removedTypeNames);

            var ret = Serialize.XmlDeserializeFromString<LyricsFinderDataType>(xml, OnUnknownElement, null, XmlKnownTypes.ToArray());

            ret.RemovedLyricServiceTypes = removedTypeNames;
            ret.DataFilePath = xmlFilePath;
            ret.InitialXml = Serialize.XmlSerializeToString(ret, XmlKnownTypes.ToArray());

            return ret;
        }


        /// <summary>
        /// Handles the UnknownElement event of the LyricsFinderDataType.Load method.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">The <see cref="XmlElementEventArgs"/> instance containing the event data.</param>
        public static void OnUnknownElement(object sender, XmlElementEventArgs e)
        {
            if (e == null) throw new ArgumentNullException(nameof(e));

            // var elName = e.Element.Name;

            // Not yet needed:
            // if (elName.Equals("MainData", StringComparison.InvariantCultureIgnoreCase))
            // {
            //     var target = (MainDataType)e.ObjectBeingDeserialized;

            //     target.MainData = MainDataType.CreateFromConfiguration();
            // }
        }


        /// <summary>
        /// Gets the path of the backup taken at every start, see <see cref="BackupAsync"/>.
        /// </summary>
        [XmlIgnore]
        public string BackupFilePath => DataFilePath + ".bak";

        /// <summary>
        /// Gets the path of the backup taken before the first data migration, see <see cref="EnsureMigrationBackupAsync"/>.
        /// </summary>
        [XmlIgnore]
        public string MigrationBackupFilePath => Path.Combine(
            Path.GetDirectoryName(DataFilePath),
            Path.GetFileNameWithoutExtension(DataFilePath) + ".pre-migration" + Path.GetExtension(DataFilePath));

        /// <summary>
        /// Whether the migration backup is in place: <c>null</c> until <see cref="EnsureMigrationBackupAsync"/> is first called.
        /// </summary>
        private bool? _isMigrationBackupOk;


        /// <summary>
        /// Copies the data file to <see cref="BackupFilePath"/>, replacing the previous backup.
        /// </summary>
        /// <returns><c>true</c> if the backup was written; otherwise, <c>false</c>.</returns>
        /// <remarks>
        /// Called once at start, right after a successful <see cref="Load"/> and before anything can save over the
        /// file, so the backup is always the last file that could be read. A file that fails to load is never
        /// backed up, so it cannot replace a good backup. A failure is logged and does not stop the start.
        /// </remarks>
        public async Task<bool> BackupAsync()
        {
            try
            {
                File.Copy(DataFilePath, BackupFilePath, true);

                return true;
            }
            catch (Exception ex) when ((ex is IOException) || (ex is UnauthorizedAccessException))
            {
                await ErrorHandling.ErrorLogAsync($"Could not back up the LyricsFinder data file to \"{BackupFilePath}\".", ex);

                return false;
            }
        }


        /// <summary>
        /// Renames a data file that could not be loaded, so that a new data file can be saved without losing it.
        /// </summary>
        /// <returns>The new path of the unreadable file, or <c>null</c> if it could not be renamed.</returns>
        /// <remarks>
        /// <see cref="BackupAsync"/> deliberately never copies a file that fails to load, so without this the new
        /// data file would overwrite the unreadable one with no copy left. The name carries the date and time, so
        /// an earlier unreadable file is never overwritten either. A failure is logged; the caller must then not
        /// save over the file.
        /// </remarks>
        public async Task<string> SetAsideUnreadableFileAsync()
        {
            var unreadablePath = Path.Combine(
                Path.GetDirectoryName(DataFilePath),
                $"{Path.GetFileNameWithoutExtension(DataFilePath)}.unreadable.{DateTime.Now:yyyy-MM-dd_HHmmss}{Path.GetExtension(DataFilePath)}");

            try
            {
                File.Move(DataFilePath, unreadablePath);

                return unreadablePath;
            }
            catch (Exception ex) when ((ex is IOException) || (ex is UnauthorizedAccessException))
            {
                await ErrorHandling.ErrorLogAsync($"Could not rename the unreadable LyricsFinder data file to \"{unreadablePath}\".", ex);

                return null;
            }
        }


        /// <summary>
        /// Makes sure the data file as it was before any migration is kept in <see cref="MigrationBackupFilePath"/>.
        /// </summary>
        /// <returns><c>true</c> if the migration backup exists, so a migration may change the data; otherwise, <c>false</c>.</returns>
        /// <remarks>
        /// <para>Call it right before a migration changes the first value. Only the first call does any work. The
        /// backup is never overwritten: if it exists already, an earlier migration took it from the older file.</para>
        /// <para>A migration must be skipped when this returns <c>false</c>, so the data is never changed without a
        /// backup. The data file itself is not saved before the start-up refresh of the lyric services is over, so
        /// it is still the file as loaded when this runs.</para>
        /// </remarks>
        public async Task<bool> EnsureMigrationBackupAsync()
        {
            if (_isMigrationBackupOk.HasValue)
                return _isMigrationBackupOk.Value;

            try
            {
                if (!File.Exists(MigrationBackupFilePath))
                    File.Copy(DataFilePath, MigrationBackupFilePath, false);

                _isMigrationBackupOk = true;
            }
            catch (Exception ex) when ((ex is IOException) || (ex is UnauthorizedAccessException) || (ex is ArgumentException))
            {
                _isMigrationBackupOk = false;

                await ErrorHandling.ErrorLogAsync($"Could not back up the LyricsFinder data file to \"{MigrationBackupFilePath}\"; the data migration is skipped.", ex);
            }

            return _isMigrationBackupOk.Value;
        }


        /// <summary>
        /// Saves this instance.
        /// </summary>
        public virtual async Task SaveAsync()
        {
            // Source: https://blog.cdemi.io/async-waiting-inside-c-sharp-locks/
            await _semaphoreSlim.WaitAsync();

            try
            {
                if (IsChanged && IsSaveOk)
                {
                    var xml = Serialize.XmlSerializeToString(this, XmlKnownTypes.ToArray());

                    await AsyncUtility.RetryOnSharingViolationAsync(() => Serialize.XmlSerializeToFile(this, DataFilePath, XmlKnownTypes.ToArray()));

                    // Only after a successful write, otherwise a failed save would look as if it had been saved
                    InitialXml = xml;
                }
            }
            finally
            {
                _semaphoreSlim.Release();
            }
        }

    }

}
