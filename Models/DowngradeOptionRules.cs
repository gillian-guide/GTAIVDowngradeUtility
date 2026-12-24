namespace GTAIVDowngradeUtilityWPF.Models;

/// <summary>
/// Single place for option compatibility rules. Every user change goes through these helpers so
/// the view model and the downgrade service always agree on what will be installed.
/// </summary>
public static class DowngradeOptionRules
{
    public static DowngradeOptions DefaultsFor(DowngradeMode mode) => mode == DowngradeMode.Multiplayer
        ? new DowngradeOptions
        {
            Mode = DowngradeMode.Multiplayer,
            MultiplayerTarget = MultiplayerTarget.Gfwl,
            InstallOpenPreCe = false,
            InstallZolikaPatch = true,
            InstallFusionFix = true,
            InstallFusionFixMin = true,
            InstallZMenu = true,
            InstallXLiveless = false,
            InstallSteamAchievements = false
        }
        : new DowngradeOptions();

    /// <summary>
    /// Removes contradictory combinations. The rules are idempotent, so calling this after every
    /// user change is safe and cheap.
    /// </summary>
    public static DowngradeOptions Normalize(DowngradeOptions options)
    {
        if (options.IsMultiplayer)
        {
            // Multiplayer keeps using ZolikaPatch; OpenPreCE and XLivelessAddon are singleplayer-only.
            if (!options.InstallZolikaPatch || options.InstallOpenPreCe || options.InstallXLiveless)
            {
                options = options with
                {
                    InstallZolikaPatch = true,
                    InstallOpenPreCe = false,
                    InstallXLiveless = false
                };
            }
        }
        else
        {
            // Singleplayer uses OpenPreCEPatch instead of ZolikaPatch.
            if (options.InstallZolikaPatch || options.InstallFusionFixMin)
            {
                options = options with
                {
                    InstallZolikaPatch = false,
                    InstallFusionFixMin = false
                };
            }
        }

        // XLivelessAddon is singleplayer-only and unavailable alongside GFWL compatibility.
        if (options.IsMultiplayer || options.IsGfwl)
        {
            if (options.InstallXLiveless)
                options = options with { InstallXLiveless = false };
        }

        // Steam achievements only exist for Steam installations and conflict with GFWL.
        if (!options.IsSteamInstall || options.IsGfwl)
        {
            if (options.InstallSteamAchievements)
                options = options with { InstallSteamAchievements = false };
        }

        // Compatibility mode: FusionFix requires at least a patch (OpenPreCE/XLiveless) when GFWL is off.
        if (!options.IsMultiplayer && options.InstallFusionFix && !options.InstallOpenPreCe &&
            !options.IsGfwl && !options.InstallXLiveless)
        {
            options = options with { InstallFusionFix = false, InstallFusionFixMin = false };
        }

        return options;
    }

    public static DowngradeOptions SwitchMode(DowngradeOptions options, DowngradeMode mode)
    {
        DowngradeOptions result = DefaultsFor(mode) with
        {
            Version = options.Version,
            FullDowngrade = options.FullDowngrade,
            DowngradeRadio = options.DowngradeRadio,
            IsSteamInstall = options.IsSteamInstall
        };

        return Normalize(result);
    }

    public static DowngradeOptions LeaveAdvanced(DowngradeOptions options) =>
        Normalize(options with
        {
            FullDowngrade = false,
            DowngradeRadio = false,
            InstallOpenPreCe = !options.IsMultiplayer,
            InstallZolikaPatch = options.IsMultiplayer,
            InstallXLiveless = !options.IsMultiplayer && !options.IsGfwl,
            InstallSteamAchievements = false,
            Version = GameVersion.Patch1080
        });

    public static DowngradeOptions WithVersion(DowngradeOptions options, GameVersion version) =>
        Normalize(options with { Version = version });

    public static DowngradeOptions WithFullDowngrade(DowngradeOptions options, bool value) =>
        Normalize(options with { FullDowngrade = value });

    public static DowngradeOptions WithDowngradeRadio(DowngradeOptions options, bool value) =>
        Normalize(options with { DowngradeRadio = value });

    public static DowngradeOptions WithGfwlCompatibility(DowngradeOptions options, bool value)
    {
        if (options.IsMultiplayer)
            return options;

        return value
            ? Normalize(options with
            {
                MakeGfwlCompatible = true,
                InstallXLiveless = false,
                InstallSteamAchievements = false
            })
            : Normalize(options with
            {
                MakeGfwlCompatible = false,
                InstallXLiveless = true,
                InstallSteamAchievements = options.IsSteamInstall
            });
    }

    public static DowngradeOptions WithOpenPreCe(DowngradeOptions options, bool value)
    {
        if (options.IsMultiplayer)
            return options;

        return Normalize(options with { InstallOpenPreCe = value, InstallZolikaPatch = false });
    }

    public static DowngradeOptions WithXLiveless(DowngradeOptions options, bool value)
    {
        if (value)
            return options.IsGfwl ? options : Normalize(options with { InstallXLiveless = true });

        return Normalize(options with { InstallXLiveless = false });
    }

    public static DowngradeOptions WithFusionFix(DowngradeOptions options, bool value)
    {
        if (!value)
            return Normalize(options with { InstallFusionFix = false, InstallFusionFixMin = false });

        DowngradeOptions result = options with { InstallFusionFix = true };

        // FusionFix in singleplayer compatibility mode requires XLiveless when neither patch nor GFWL is used.
        if (!result.IsMultiplayer && !result.InstallOpenPreCe && !result.IsGfwl && !result.InstallXLiveless)
            result = result with { InstallXLiveless = true };

        return Normalize(result);
    }

    public static DowngradeOptions WithFusionFixMin(DowngradeOptions options, bool value) =>
        Normalize(options with { InstallFusionFixMin = value });

    public static DowngradeOptions WithZMenu(DowngradeOptions options, bool value) =>
        Normalize(options with { InstallZMenu = value });

    public static DowngradeOptions WithSteamAchievements(DowngradeOptions options, bool value) =>
        Normalize(options with { InstallSteamAchievements = value });

    public static DowngradeOptions WithMultiplayerTarget(DowngradeOptions options, MultiplayerTarget target)
    {
        if (!options.IsMultiplayer)
            return options;

        DowngradeOptions result = options with { MultiplayerTarget = target };
        result = target switch
        {
            MultiplayerTarget.Gfwl => result with
            {
                InstallFusionFixMin = result.InstallFusionFix,
                InstallSteamAchievements = false
            },
            MultiplayerTarget.Gtac => result with
            {
                InstallFusionFixMin = false,
                InstallSteamAchievements = result.IsSteamInstall
            },
            _ => result with
            {
                InstallFusionFixMin = result.InstallFusionFix,
                InstallSteamAchievements = false
            }
        };

        return Normalize(result);
    }
}
