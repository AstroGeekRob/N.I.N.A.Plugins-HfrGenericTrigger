using NINA.Core.Utility;
using NINA.Plugin;
using NINA.Plugin.Interfaces;
using NINA.Profile;
using NINA.Profile.Interfaces;
using System;
using System.ComponentModel;
using System.ComponentModel.Composition;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Settings = AstroGeekRob.NINA.HfrGenericTrigger.Properties.Settings;

namespace AstroGeekRob.NINA.HfrGenericTrigger; 

/// <summary>
/// Main entry point for the HfrGenericTrigger plugin.
/// Handles global initialization and profile-specific default settings management.
/// </summary>
[Export(typeof(IPluginManifest))]
public class HfrGenericTrigger : PluginBase, INotifyPropertyChanged {
	private readonly IPluginOptionsAccessor pluginSettings;
	private readonly IProfileService profileService;

	[ImportingConstructor]
	public HfrGenericTrigger(IProfileService profileService, IOptionsVM options) {
		if (Settings.Default.UpdateSettings) {
			Settings.Default.Upgrade();
			Settings.Default.UpdateSettings = false;
			CoreUtil.SaveSettings(Settings.Default);
		}

		// Sets up the profile service so defaults can scale per equipment profile
		this.pluginSettings = new PluginOptionsAccessor(profileService, Guid.Parse(this.Identifier));
		this.profileService = profileService;
		this.profileService.ProfileChanged += ProfileService_ProfileChanged;
	}

	public override Task Initialize() {
		return Task.CompletedTask;
	}

	public override Task Teardown() {
		// Unregister profile event to prevent memory leaks
		profileService.ProfileChanged -= ProfileService_ProfileChanged;
		return base.Teardown();
	}

	private void ProfileService_ProfileChanged(object sender, EventArgs e) {
		// Trigger notification bindings if global profile defaults update
		RaisePropertyChanged(nameof(DefaultHfrThresholdPercent));
		RaisePropertyChanged(nameof(DefaultSampleSize));
	}

	// Exposed properties to manage global plugin configurations
	public int DefaultHfrThresholdPercent {
		get => pluginSettings.GetValueInt32(nameof(DefaultHfrThresholdPercent), 20);
		set {
			pluginSettings.SetValueInt32(nameof(DefaultHfrThresholdPercent), value);
			RaisePropertyChanged();
		}
	}

	public int DefaultSampleSize {
		get => pluginSettings.GetValueInt32(nameof(DefaultSampleSize), 5);
		set {
			pluginSettings.SetValueInt32(nameof(DefaultSampleSize), value);
			RaisePropertyChanged();
		}
	}

	public event PropertyChangedEventHandler PropertyChanged;
	protected void RaisePropertyChanged([CallerMemberName] string propertyName = null) {
		this.PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
	}
}