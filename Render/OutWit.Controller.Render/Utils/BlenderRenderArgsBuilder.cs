using OutWit.Controller.Render.Model;

namespace OutWit.Controller.Render.Utils;

/// <summary>
/// Pure static helpers that build the Blender CLI Python configuration arguments
/// used by <see cref="BlenderRunner"/>. Stateless — every method produces a
/// snippet from its inputs only. Extracted from BlenderRunner to keep the
/// orchestrator under the 600-line readability ceiling.
/// </summary>
internal static class BlenderRenderArgsBuilder
{
    #region Constants

    /// <summary>
    /// GPU backends Blender's Cycles compute-device picker can try in order.
    /// Probed at script time; first one with non-CPU devices wins.
    /// </summary>
    private static readonly string[] GPU_BACKEND_CANDIDATES = ["OPTIX", "CUDA", "HIP", "METAL"];

    /// <summary>Blender's file format of a multilayer OpenEXR (the <c>-F</c> token and the Python value).</summary>
    public const string MULTI_LAYER_FILE_FORMAT = "OPEN_EXR_MULTILAYER";

    /// <summary>Blender 5's media type that offers the multilayer format.</summary>
    public const string MULTI_LAYER_MEDIA_TYPE = "MULTI_LAYER_IMAGE";

    /// <summary>The codec a multilayer EXR is written with: lossless, and readable by every EXR reader.</summary>
    public const string MULTI_LAYER_CODEC = "ZIP";

    /// <summary>
    /// Blender's switch that keeps the Python a scene carries from running (registered text scripts,
    /// Python drivers), whatever the preferences of the machine's user say. Scripts given on the command
    /// line (<c>--python</c>, <c>--python-expr</c>) still run.
    /// </summary>
    public const string DISABLE_AUTOEXEC = "--disable-autoexec";

    /// <summary>
    /// What names the GPU macOS gives a virtual machine (<c>Apple Paravirtual device</c>), in lower case:
    /// Cycles lists it as a Metal device, and a render on it does not end.
    /// </summary>
    private const string PARAVIRTUAL_GPU = "paravirtual";

    /// <summary>
    /// What the device configuration's lines assume, bound by the lines themselves: Blender's module and
    /// the scene they configure, the context scene (the one Blender's command line renders).
    /// </summary>
    private static readonly string[] SCENE_PYTHON = ["import bpy", "scene = bpy.context.scene"];

    #endregion

    #region Public

    /// <summary>
    /// The start of every Blender command line the controller builds: background mode, the Python of the
    /// scene switched off (<see cref="DISABLE_AUTOEXEC"/>), and the scene to open when there is one. The
    /// controller runs Blender without <c>--factory-startup</c>, so the node user's preferences apply: one
    /// that allows scripts to run would otherwise let every scene the node opens run its Python.
    /// </summary>
    /// <param name="blendFilePath">The scene to open, or null for none.</param>
    /// <returns><c>-b --disable-autoexec</c>, followed by the quoted scene path when there is one.</returns>
    public static string BuildBackgroundArgs(string? blendFilePath = null)
    {
        return string.IsNullOrEmpty(blendFilePath)
            ? $"-b {DISABLE_AUTOEXEC}"
            : $"-b {DISABLE_AUTOEXEC} \"{blendFilePath}\"";
    }

    /// <summary>
    /// Cycles device-selection Python. <paramref name="forcedDevice"/>:
    /// <c>null</c> = auto-probe (try each available GPU backend in candidate order, first wins);
    /// <c>CPU</c> = force CPU; a specific GPU backend = enable ONLY that backend (still probing all
    /// candidates for the availability report, so the smart fallback keeps full info). The availability
    /// report (<c>OUTWIT_RENDER_AVAILABLE</c>) always lists every backend whose devices enumerate.
    /// The lines start by binding what they use, <c>bpy</c> and <c>scene</c> (the context scene), so they
    /// run as they are in a bare <c>exec</c> (the device diagnostics probe), and after a caller's own
    /// lines, which bind the same scene.
    /// A virtual machine's paravirtual GPU (<see cref="PARAVIRTUAL_GPU"/>) is no GPU here: Cycles lists it
    /// and never ends a render on it, which no fallback could notice. It is neither reported as available
    /// nor selected.
    /// </summary>
    /// <param name="engine">The render engine.</param>
    /// <param name="forcedDevice">The Cycles device to force; null to probe.</param>
    /// <returns>The script lines.</returns>
    public static IReadOnlyList<string> BuildDeviceConfigurationPython(RenderEngine engine, RenderDevice? forcedDevice)
    {
        if (engine != RenderEngine.Cycles)
        {
            // Blender renamed the EEVEE engine id across versions: 4.2–4.x use 'BLENDER_EEVEE_NEXT',
            // 5.x (the bundled runtime) uses 'BLENDER_EEVEE'. Pick whichever the running Blender
            // actually exposes so Eevee / Grease Pencil work regardless of bundled version.
            var preferred = GetBlenderEngineArgument(engine);
            return
            [
                .. SCENE_PYTHON,
                "_engine_keys = bpy.types.RenderSettings.bl_rna.properties['engine'].enum_items.keys()",
                $"scene.render.engine = '{preferred}' if '{preferred}' in _engine_keys else ('BLENDER_EEVEE' if 'BLENDER_EEVEE' in _engine_keys else '{preferred}')",
                "print('OUTWIT_RENDER_AVAILABLE=')",
                "print('OUTWIT_RENDER_BACKEND=' + scene.render.engine)",
                $"print('OUTWIT_RENDER_MESSAGE=Using {GetRenderEngineDisplayName(engine)} render path')",
                // Flush so the markers survive even if the later render aborts (SIGABRT) without flushing.
                "import sys; sys.stdout.flush()"
            ];
        }

        if (forcedDevice == RenderDevice.CPU)
        {
            return
            [
                .. SCENE_PYTHON,
                "scene.render.engine = 'CYCLES'",
                "scene.cycles.device = 'CPU'",
                "print('OUTWIT_RENDER_AVAILABLE=')",
                "print('OUTWIT_RENDER_BACKEND=CPU')",
                "print('OUTWIT_RENDER_MESSAGE=Forced CPU fallback after GPU render failure')",
                "import sys; sys.stdout.flush()"
            ];
        }

        // Availability is ALWAYS probed across every candidate (so the fallback ladder keeps full info),
        // but the try-list is narrowed to a single backend when one is forced.
        var availableLiteral = "[" + string.Join(", ", GPU_BACKEND_CANDIDATES.Select(ToPythonStringLiteral)) + "]";
        var tryCandidates = forcedDevice is { } forced
            ? new[] { forced.ToString() }
            : GPU_BACKEND_CANDIDATES;
        var tryLiteral = "[" + string.Join(", ", tryCandidates.Select(ToPythonStringLiteral)) + "]";

        return
        [
            .. SCENE_PYTHON,
            "scene.render.engine = 'CYCLES'",
            "scene.cycles.device = 'CPU'",
            "prefs = bpy.context.preferences.addons['cycles'].preferences if 'cycles' in bpy.context.preferences.addons else None",
            "selected_backend = 'CPU'",
            "def _outwit_is_gpu(device):",
            $"    return getattr(device, 'type', 'CPU') != 'CPU' and '{PARAVIRTUAL_GPU}' not in str(getattr(device, 'name', '')).lower()",
            "def _outwit_refresh_devices():",
            "    if prefs is None:",
            "        return []",
            "    refresh = getattr(prefs, 'refresh_devices', None)",
            "    if callable(refresh):",
            "        refresh()",
            "    else:",
            "        get_devices = getattr(prefs, 'get_devices', None)",
            "        if callable(get_devices):",
            "            get_devices()",
            "    return list(getattr(prefs, 'devices', []))",
            "def _outwit_try_backend(backend):",
            "    if prefs is None:",
            "        return False",
            "    try:",
            "        prefs.compute_device_type = backend",
            "        devices = _outwit_refresh_devices()",
            "        gpu_devices = [device for device in devices if _outwit_is_gpu(device)]",
            "        if len(gpu_devices) == 0:",
            "            return False",
            "        for device in devices:",
            "            device.use = _outwit_is_gpu(device)",
            "        scene.cycles.device = 'GPU'",
            "        return True",
            "    except Exception:",
            "        return False",
            "available_backends = []",
            $"for backend in {availableLiteral}:",
            "    if prefs is None:",
            "        break",
            "    try:",
            "        prefs.compute_device_type = backend",
            "        devices = _outwit_refresh_devices()",
            "        gpu_devices = [device for device in devices if _outwit_is_gpu(device)]",
            "        if len(gpu_devices) > 0:",
            "            available_backends.append(backend)",
            "    except Exception:",
            "        pass",
            $"for backend in {tryLiteral}:",
            "    if _outwit_try_backend(backend):",
            "        selected_backend = backend",
            "        break",
            "selection_message = ('Selected ' + selected_backend) if selected_backend != 'CPU' else ('No GPU backend available; falling back to CPU' if len(available_backends) == 0 else 'GPU backend probe succeeded but Blender still fell back to CPU')",
            "print('OUTWIT_RENDER_AVAILABLE=' + ','.join(available_backends))",
            "print('OUTWIT_RENDER_BACKEND=' + str(selected_backend))",
            "print('OUTWIT_RENDER_MESSAGE=' + selection_message)",
            // Flush so the markers reach us even if the later render aborts (SIGABRT) before flushing.
            "import sys; sys.stdout.flush()"
        ];
    }

    public static IReadOnlyList<string> BuildEngineConfigurationPython(RenderOptionsData options)
    {
        var pythonLines = new List<string>();

        if (options.Samples > 0)
        {
            switch (options.Engine)
            {
                case RenderEngine.Cycles:
                    pythonLines.Add($"scene.cycles.samples = {options.Samples}");
                    break;
                case RenderEngine.Eevee:
                case RenderEngine.GreasePencil:
                    pythonLines.Add("eevee = getattr(scene, 'eevee', None)");
                    pythonLines.Add("if eevee is not None:");
                    pythonLines.Add($"    setattr(eevee, 'taa_render_samples', {options.Samples}) if hasattr(eevee, 'taa_render_samples') else None");
                    pythonLines.Add($"    setattr(eevee, 'taa_samples', {options.Samples}) if hasattr(eevee, 'taa_samples') else None");
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(options.Engine), options.Engine, null);
            }
        }

        if (options.Denoise)
        {
            switch (options.Engine)
            {
                case RenderEngine.Cycles:
                    pythonLines.Add("scene.cycles.use_denoising = True");
                    break;
                case RenderEngine.Eevee:
                case RenderEngine.GreasePencil:
                    pythonLines.Add("eevee = getattr(scene, 'eevee', None)");
                    pythonLines.Add("if eevee is not None and hasattr(eevee, 'use_taa_reprojection'):");
                    pythonLines.Add("    eevee.use_taa_reprojection = True");
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(options.Engine), options.Engine, null);
            }
        }

        return pythonLines;
    }

    public static IReadOnlyList<string> BuildImageOutputConfigurationPython(RenderOptionsData options)
    {
        var lines = new List<string>();

        // Multilayer EXR first: the media type, the format and the codec are set before the colour
        // mode and depth, which depend on the format.
        if (options.Format == RenderFormat.EXRMultiLayer)
            lines.AddRange(BuildMultiLayerFormatPython());

        // Colour channels. Default reproduces legacy behaviour: force RGB for the 8-bit formats,
        // leave EXR to the scene. RGBA enables alpha output (transparent renders / compositing).
        // Guarded like color_depth: not every mode is valid for every format (JPEG cannot carry
        // alpha) and Blender raises on an unsupported value.
        var colorMode = options.ColorMode switch
        {
            RenderColorMode.RGB => "RGB",
            RenderColorMode.RGBA => "RGBA",
            _ => options.Format is RenderFormat.PNG or RenderFormat.JPEG or RenderFormat.TIFF or RenderFormat.WEBP
                ? "RGB"
                : null
        };
        if (colorMode is not null)
        {
            lines.Add("try:");
            lines.Add($"    scene.render.image_settings.color_mode = '{colorMode}'");
            lines.Add("except (TypeError, ValueError):");
            lines.Add("    pass");
        }

        // Film/world transparency. Default leaves the scene's own setting untouched.
        switch (options.FilmTransparent)
        {
            case RenderFilmTransparency.Transparent:
                lines.Add("scene.render.film_transparent = True");
                break;
            case RenderFilmTransparency.Opaque:
                lines.Add("scene.render.film_transparent = False");
                break;
        }

        // Bit depth. Default leaves the scene/format default untouched, except for a multilayer EXR, which
        // is always set (half unless 32-bit is asked). Guarded because not every depth is valid for every
        // format and Blender raises on an unsupported value.
        var colorDepth = ResolveColorDepth(options);
        if (colorDepth is not null)
        {
            lines.Add("try:");
            lines.Add($"    scene.render.image_settings.color_depth = '{colorDepth}'");
            lines.Add("except (TypeError, ValueError):");
            lines.Add("    pass");
        }

        lines.AddRange(BuildObjectIndexPassPython(options));

        return lines;
    }

    /// <summary>
    /// Blender's multilayer OpenEXR with the ZIP codec. In Blender 5 the multilayer format is offered only
    /// once the media type is <c>MULTI_LAYER_IMAGE</c>, so the media type is set first (Blender 4 has no
    /// media type: the format alone does it there). Each step is guarded, so a refusal never skips the rest
    /// of the configuration; the command line's <c>-F OPEN_EXR_MULTILAYER</c> asks for the same format.
    /// </summary>
    /// <returns>The script lines.</returns>
    public static IReadOnlyList<string> BuildMultiLayerFormatPython()
    {
        return
        [
            "_outwit_image = scene.render.image_settings",
            "try:",
            $"    if '{MULTI_LAYER_MEDIA_TYPE}' in _outwit_image.bl_rna.properties['media_type'].enum_items.keys():",
            $"        _outwit_image.media_type = '{MULTI_LAYER_MEDIA_TYPE}'",
            "except (KeyError, AttributeError, TypeError, ValueError):",
            "    pass",
            "try:",
            $"    _outwit_image.file_format = '{MULTI_LAYER_FILE_FORMAT}'",
            "except (TypeError, ValueError):",
            "    pass",
            "try:",
            $"    _outwit_image.exr_codec = '{MULTI_LAYER_CODEC}'",
            "except (AttributeError, TypeError, ValueError):",
            "    pass"
        ];
    }

    /// <summary>
    /// Cycles' object index pass, switched on for every view layer of the scene, and so for every layer
    /// that renders whichever of them are in use. Nothing for Eevee and Grease Pencil, which write no
    /// such pass, and nothing when <see cref="RenderOptionsData.PassObjectIndex"/> is off. The denoiser is
    /// not touched: it stays as <see cref="RenderOptionsData.Denoise"/> and the scene have it.
    /// </summary>
    /// <param name="options">The render options.</param>
    /// <returns>The script lines; empty when the pass is not asked for or the engine is not Cycles.</returns>
    public static IReadOnlyList<string> BuildObjectIndexPassPython(RenderOptionsData options)
    {
        if (!options.PassObjectIndex || options.Engine != RenderEngine.Cycles)
            return [];

        return
        [
            "for _outwit_layer in scene.view_layers:",
            "    try:",
            "        _outwit_layer.use_pass_object_index = True",
            "    except (AttributeError, TypeError):",
            "        pass"
        ];
    }

    public static IReadOnlyList<string> BuildViewLayerRecoveryPython()
    {
        return
        [
            "view_layers = list(scene.view_layers)",
            "if len(view_layers) > 0 and not any(bool(getattr(layer, 'use', True)) for layer in view_layers):",
            "    for layer in view_layers:",
            "        layer.use = True",
            "    print('OUTWIT_RENDER_RECOVERY=All view layers were disabled; temporarily enabled them for this render')"
        ];
    }

    public static string GetBlenderEngineArgument(RenderEngine engine)
    {
        return engine switch
        {
            RenderEngine.Cycles => "CYCLES",
            RenderEngine.Eevee => "BLENDER_EEVEE_NEXT",
            RenderEngine.GreasePencil => "BLENDER_EEVEE_NEXT",
            _ => throw new ArgumentOutOfRangeException(nameof(engine), engine, null)
        };
    }

    public static string GetRenderEngineDisplayName(RenderEngine engine)
    {
        return engine switch
        {
            RenderEngine.Cycles => "Cycles",
            RenderEngine.Eevee => "Eevee/Eevee Next",
            RenderEngine.GreasePencil => "Grease Pencil",
            _ => throw new ArgumentOutOfRangeException(nameof(engine), engine, null)
        };
    }

    public static string BuildPythonExecArgument(IReadOnlyList<string> pythonLines)
    {
        var pythonScript = string.Join("\n", pythonLines);
        return $"--python-expr \"exec({ToPythonStringLiteral(pythonScript)})\"";
    }

    public static string ToPythonStringLiteral(string value)
    {
        return $"'{value.Replace("\\", "\\\\").Replace("'", "\\'").Replace("\r", string.Empty).Replace("\n", "\\n")}'";
    }

    public static string FormatToBlenderArg(RenderFormat format)
    {
        return format switch
        {
            RenderFormat.PNG => "PNG",
            RenderFormat.EXR => "OPEN_EXR",
            RenderFormat.JPEG => "JPEG",
            RenderFormat.TIFF => "TIFF",
            RenderFormat.WEBP => "WEBP",
            RenderFormat.EXRMultiLayer => MULTI_LAYER_FILE_FORMAT,
            _ => "PNG"
        };
    }

    public static string FormatToExtension(RenderFormat format)
    {
        return format switch
        {
            RenderFormat.PNG => ".png",
            RenderFormat.EXR => ".exr",
            RenderFormat.JPEG => ".jpg",
            RenderFormat.TIFF => ".tif",
            RenderFormat.WEBP => ".webp",
            RenderFormat.EXRMultiLayer => ".exr",
            _ => ".png"
        };
    }

    #endregion

    #region Tools

    private static string? ResolveColorDepth(RenderOptionsData options)
    {
        // A multilayer EXR has no 8-bit depth: Default and Eight (which preflight refuses) write half.
        if (options.Format == RenderFormat.EXRMultiLayer)
            return options.ColorDepth == RenderColorDepth.ThirtyTwo ? "32" : "16";

        return options.ColorDepth switch
        {
            RenderColorDepth.Eight => "8",
            RenderColorDepth.Sixteen => "16",
            RenderColorDepth.ThirtyTwo => "32",
            _ => null
        };
    }

    #endregion
}
