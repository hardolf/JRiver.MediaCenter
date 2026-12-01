// Authors: Bent, with Claude Opus 5.5 (Anthropic)
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Configuration;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;

using MediaCenter.SharedComponents;

namespace MediaCenter.LyricsFinder.Model.Helpers
{

    /// <summary>
    /// Private configuration section handler for LyricsFinderCore.
    /// </summary>
    /// <seealso cref="System.Configuration.ConfigurationSection" />
    [ComVisible(false)]
    [Serializable]
    public static class LyricsFinderCoreConfigurationSectionHandler
    {

        private const string _localAppDataFilePropertyName = "localAppDataFile";

        private static Configuration _configuration;
        private static AppSettingsSection _configurationSection;
        private static Assembly _assembly;


        /// <summary>
        /// Gets the local data file path, as written in the configuration file.
        /// </summary>
        /// <returns>
        /// The local data file path, environment variables not expanded.
        /// </returns>
        public static string LocalAppDataFile => Instance?.Settings[_localAppDataFilePropertyName]?.Value ?? string.Empty;

        /// <summary>
        /// Gets the instance.
        /// </summary>
        /// <value>
        /// The instance.
        /// </value>
        /// <exception cref="ConfigurationErrorsException">Configuration section not defined.</exception>
        private static AppSettingsSection Instance
        {
            get
            {
                // Get the configuration section handler fom file only once
                if (_configurationSection == null)
                {
                    var configFile = Utility.GetAppSettingsFilePath(_assembly);

                    try
                    {
                        var map = new ExeConfigurationFileMap
                        {
                            ExeConfigFilename = configFile
                        };

                        _configuration = ConfigurationManager.OpenMappedExeConfiguration(map, ConfigurationUserLevel.None);

                        using (new AddinCustomConfigResolveHelper(_assembly))
                        {
                            _configurationSection = _configuration.GetSection(Utility.AppSettingsSectionName) as AppSettingsSection;
                        }
                    }
                    catch (Exception ex)
                    {
                        throw new ConfigurationErrorsException($"Error getting configuration section \"{Utility.AppSettingsSectionName}\" in \"{configFile}\".", ex);
                    }

                    if ((LicenseManager.UsageMode != LicenseUsageMode.Designtime) && !(_configurationSection != null))
                        throw new ConfigurationErrorsException($"Configuration section \"{Utility.AppSettingsSectionName}\" is not defined in \"{configFile}\".");
                }

                return _configurationSection;
            }
        }

        /// <summary>
        /// Initializes the LyricsFinder private configuration handler.
        /// </summary>
        /// <param name="assembly">The assembly.</param>
        public static void Init(Assembly assembly)
        {
            _assembly = assembly;
        }

    }

}
