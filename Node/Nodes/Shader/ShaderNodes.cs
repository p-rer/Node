using System.Diagnostics;
using Node.Editor.Attributes;
using Node.Graph;
using Node.Graph.Attributes;
using Node.Localize;
using Node.Utility;
using Node.ValueTypes;
using Vortice.DCommon;
using Vortice;
using Vortice.Direct2D1;
using Vortice.DXGI;
using Vortice.Mathematics;
using AlphaMode = Vortice.DCommon.AlphaMode;
using MediaColors = System.Windows.Media.Colors;

namespace Node.Nodes.Shader;

/// <summary>
/// Evaluates the existing math expression graph as a Direct2D custom pixel shader.
/// Expressions outside the supported HLSL subset retain the CPU rasterizer fallback.
/// </summary>
[Node(typeof(ShaderCategory), nameof(TextNode.ShaderTextureNode),
    nameof(TextNode.ShaderTextureNodeDescription), typeof(TextNode))]
public sealed class ShaderTextureNode : NodeLogic
{
    private const int MaxCpuFallbackExpressionNodes = 65536;
    private const int MaxCpuFallbackExpressionDepth = 256;
    private const int MaxCpuFallbackParallelism = 8;
    private const long MaxCpuFallbackNodeEvaluations = 16_000_000;

    private ID2D1Bitmap1? _bitmap;
    private VideoEffectsLoader? _gpuEffect;
    private ID2D1Bitmap1? _gpuInputBitmap;
    private ID2D1Bitmap1? _gpuRenderedBitmap;
    private ID2D1Image? _cachedOutput;
    private ID2D1CommandList? _centeredOutputCommandList;
    private Guid _gpuShaderId;
    private int _gpuInputWidth;
    private int _gpuInputHeight;
    private Expression? _cachedRed;
    private Expression? _cachedGreen;
    private Expression? _cachedBlue;
    private Expression? _cachedAlpha;
    private int _cachedWidth;
    private int _cachedHeight;
    private IntPtr _cachedDeviceContext;
    private object? _cachedDevices;
    private object? _gpuDevices;
    private IntPtr _gpuDeviceContext;

    [InputPort(nameof(TextNode.ShaderRedChannel), nameof(TextNode.ShaderChannelDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public Expression Red
    {
        get => GetInput<Expression>() ?? Expression.Rational(0);
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ShaderGreenChannel), nameof(TextNode.ShaderChannelDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public Expression Green
    {
        get => GetInput<Expression>() ?? Expression.Rational(0);
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ShaderBlueChannel), nameof(TextNode.ShaderChannelDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public Expression Blue
    {
        get => GetInput<Expression>() ?? Expression.Rational(0);
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ShaderAlphaChannel), nameof(TextNode.ShaderChannelDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public Expression Alpha
    {
        get => GetInput<Expression>() ?? Expression.Rational(1);
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ShapeWidthLabel), nameof(TextNode.ShapeWidthDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 512, Digits = 0, Default = 128)]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public float Width
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [InputPort(nameof(TextNode.ShapeHeightLabel), nameof(TextNode.ShapeHeightDescription), typeof(TextNode))]
    [NumberPortControl(Min = 1, Max = 512, Digits = 0, Default = 128)]
    [PortColorSetting(nameof(MediaColors.DarkOrange))]
    public float Height
    {
        get => GetInput<float>();
        set => SetInput(value);
    }

    [OutputPort(nameof(TextNode.OutputImagePortLabel), nameof(TextNode.TextureOutputDescription), typeof(TextNode))]
    [PortColorSetting(nameof(MediaColors.CornflowerBlue))]
    public ImageWrapper? Output
    {
        get => GetOutput<ImageWrapper>();
        set => SetOutput(value);
    }

    protected override async Task Calculate()
    {
        if (EvaluationContext is null)
            throw new NullReferenceException(nameof(EvaluationContext));

        SetEvaluationStage("reading shader inputs");
        var redTask = GetInputAsync<Expression>(nameof(Red));
        var greenTask = GetInputAsync<Expression>(nameof(Green));
        var blueTask = GetInputAsync<Expression>(nameof(Blue));
        var alphaTask = GetInputAsync<Expression>(nameof(Alpha));
        var widthTask = GetInputAsync<float>(nameof(Width));
        var heightTask = GetInputAsync<float>(nameof(Height));
        await Task.WhenAll(redTask, greenTask, blueTask, alphaTask, widthTask, heightTask);
        var red = redTask.Result ?? Expression.Rational(0);
        var green = greenTask.Result ?? Expression.Rational(0);
        var blue = blueTask.Result ?? Expression.Rational(0);
        var alpha = alphaTask.Result ?? Expression.Rational(1);
        var requestedWidth = widthTask.Result;
        var requestedHeight = heightTask.Result;
        var width = Math.Clamp((int)MathF.Round(float.IsFinite(requestedWidth) ? requestedWidth : 128), 1, 512);
        var height = Math.Clamp((int)MathF.Round(float.IsFinite(requestedHeight) ? requestedHeight : 128), 1, 512);
        var channels = new[] { red, green, blue, alpha };
        var dc = EvaluationContext.Devices.DeviceContext;

        if (_cachedOutput is not null &&
            _cachedWidth == width && _cachedHeight == height &&
            _cachedDeviceContext == dc.NativePointer &&
            ReferenceEquals(_cachedDevices, EvaluationContext.Devices) &&
            Equals(_cachedRed, channels[0]) &&
            Equals(_cachedGreen, channels[1]) &&
            Equals(_cachedBlue, channels[2]) &&
            Equals(_cachedAlpha, channels[3]))
        {
            SetOutputWithoutPreview(new ImageWrapper { Image = _cachedOutput }, nameof(Output));
            return;
        }

        // Constant textures are cheaper to fill once on the CPU than to create a GPU effect.
        var hasSpatialExpression = channels.Any(channel =>
            channel.Kind is not ExpressionKind.Constant and not ExpressionKind.SymbolicConstant);
        using var progress = hasSpatialExpression ? ShaderCompilationProgress.Begin() : null;

        string? compileError = null;
        byte[] shaderBytecode = [];
        float[] shaderConstants = [];
        var canCompileGpu = false;
        if (hasSpatialExpression)
        {
            SetEvaluationStage("compiling HLSL shader");
            progress?.Report("compiling HLSL shader");
            // D3DCompile is a synchronous native compiler. Keep its CPU work off the
            // calling thread and do not bind subsequent graph-evaluation continuations
            // to a WPF Dispatcher.
            var compileTimer = Stopwatch.StartNew();
            var compilation = await Task.Run(() =>
            {
                var success = ShaderHlslCompiler.TryCompile(
                    channels, out var bytecode, out var constants, out var error);
                return (success, bytecode, constants, error);
            });
            Debug.WriteLine($"[ShaderTextureNode] HLSL compile/cache: {compileTimer.ElapsedMilliseconds} ms; gpu={compilation.success}; uniforms={compilation.constants.Length}.");
            canCompileGpu = compilation.success;
            shaderBytecode = compilation.bytecode;
            shaderConstants = compilation.constants;
            compileError = compilation.error;
            Debug.WriteLine($"[ShaderTextureNode] HLSL translation/compile/cache: {compileTimer.ElapsedMilliseconds} ms; uniforms={shaderConstants.Length}; gpu={canCompileGpu}.");
        }
        if (!await InputsStillMatchAsync(channels, width, height))
        {
            await Calculate();
            return;
        }

        if (canCompileGpu)
        {
            SetEvaluationStage("creating Direct2D shader effect");
            progress?.Report("creating Direct2D shader effect");
            var gpuSetupTimer = Stopwatch.StartNew();
            try
            {
                if (_gpuEffect is not null &&
                    (!ReferenceEquals(_gpuDevices, EvaluationContext.Devices) ||
                     _gpuDeviceContext != dc.NativePointer))
                {
                    DisposeGpuResources();
                    _cachedOutput = null;
                }

                var shaderId = VideoEffectsLoader.RegisterShader(shaderBytecode);
                if (shaderId == Guid.Empty)
                    throw new InvalidOperationException("The runtime GPU shader variant limit has been reached.");

                var gpuEffect = _gpuEffect;
                var constantVectorCount = (shaderConstants.Length + 3) / 4;
                if (gpuEffect is null || _gpuShaderId != shaderId)
                {
                    DisposeGpuResources();
                    
                    var properties = new List<(Type type, string name)>
                    {
                        (typeof(float), "Width"),
                        (typeof(float), "Height"),
                        (typeof(System.Numerics.Vector2), "Padding")
                    };
                    for (var i = 0; i < constantVectorCount; i++)
                        properties.Add((typeof(System.Numerics.Vector4), $"Constants{i}"));

                    gpuEffect = VideoEffectsLoader.LoadEffectSync(
                        properties, shaderId, EvaluationContext, 1);
                    _gpuEffect = gpuEffect;
                    _gpuShaderId = shaderId;
                    _gpuDevices = EvaluationContext.Devices;
                    _gpuDeviceContext = dc.NativePointer;
                }

                var gpuInputBitmap = _gpuInputBitmap;
                if (gpuInputBitmap is null || _gpuInputWidth != width || _gpuInputHeight != height)
                {
                    _gpuInputBitmap?.Dispose();
                    _gpuInputBitmap = null;
                    gpuInputBitmap = null;
                    var properties = new BitmapProperties1(
                        new PixelFormat(Format.B8G8R8A8_UNorm, AlphaMode.Premultiplied),
                        96f,
                        96f);
                    gpuInputBitmap = dc.CreateBitmap(new SizeI(width, height), IntPtr.Zero, 0, properties);
                    _gpuInputBitmap = gpuInputBitmap;
                    _gpuInputWidth = width;
                    _gpuInputHeight = height;
                }

                var shaderValues = new object[constantVectorCount + 3];
                shaderValues[0] = (float)width;
                shaderValues[1] = (float)height;
                shaderValues[2] = System.Numerics.Vector2.Zero;
                for (var i = 0; i < constantVectorCount; i++)
                {
                    var index = i * 4;
                    shaderValues[i + 3] = new System.Numerics.Vector4(
                        shaderConstants[index],
                        index + 1 < shaderConstants.Length ? shaderConstants[index + 1] : 0f,
                        index + 2 < shaderConstants.Length ? shaderConstants[index + 2] : 0f,
                        index + 3 < shaderConstants.Length ? shaderConstants[index + 3] : 0f);
                }
                gpuEffect.SetValue(shaderValues);
                if (!gpuEffect.Update(out var gpuOutput, EvaluationContext, gpuInputBitmap) ||
                    gpuOutput is null)
                    throw new InvalidOperationException("Direct2D did not produce a shader output image.");

                Debug.WriteLine($"[ShaderTextureNode] Direct2D effect setup/image-graph creation: {gpuSetupTimer.ElapsedMilliseconds} ms. Pixel execution is deferred until the output image is consumed.");
                if (!await InputsStillMatchAsync(channels, width, height))
                {
                    await Calculate();
                    return;
                }

                SetEvaluationStage("rasterizing GPU shader output");
                progress?.Report("rasterizing GPU shader output");

                // Command lists only record DrawImage; their bounds can be valid even if
                // the custom pixel shader fails when Direct2D eventually executes it.
                // Materialize the shader into a GPU bitmap here so EndDraw reports the
                // real execution error inside this node's GPU-to-CPU fallback boundary.
                var renderedBitmap = RasterizeGpuOutput(gpuOutput, width, height);
                bool inputsStillMatchAfterRasterization;
                try
                {
                    SetEvaluationStage("validating shader inputs after rasterization");
                    inputsStillMatchAfterRasterization =
                        await InputsStillMatchAsync(channels, width, height);
                }
                catch
                {
                    renderedBitmap.Dispose();
                    throw;
                }

                if (!inputsStillMatchAfterRasterization)
                {
                    renderedBitmap.Dispose();
                    await Calculate();
                    return;
                }

                ID2D1CommandList centeredOutput;
                try
                {
                    SetEvaluationStage("validating shader output graph");
                    progress?.Report("validating shader output graph");
                    centeredOutput = CenterOrigin(renderedBitmap, width, height);
                }
                catch
                {
                    renderedBitmap.Dispose();
                    throw;
                }

                var previousRenderedBitmap = _gpuRenderedBitmap;
                _gpuRenderedBitmap = renderedBitmap;
                _centeredOutputCommandList?.Dispose();
                _centeredOutputCommandList = centeredOutput;
                previousRenderedBitmap?.Dispose();
                _bitmap?.Dispose();
                _bitmap = null;
                _cachedOutput = centeredOutput;
                CacheInputs(channels, width, height, dc.NativePointer, EvaluationContext.Devices);
                SetOutputWithoutPreview(new ImageWrapper { Image = centeredOutput }, nameof(Output));
                Debug.WriteLine("[ShaderTextureNode] GPU output published; returning deferred image to graph evaluation.");
                return;
            }
            catch (Exception ex) when (!ExceptionPolicy.IsFatal(ex))
            {
                Debug.WriteLine($"[ShaderTextureNode] GPU rendering failed; using CPU fallback: {ex}");
                DisposeGpuResources();
                _cachedOutput = null;
            }
        }
        else if (hasSpatialExpression && compileError is not null)
        {
            Debug.WriteLine($"[ShaderTextureNode] GPU compilation unavailable; using CPU fallback: {compileError}");
        }

        // Release any previous GPU resources even when the bounded fallback is rejected.
        DisposeGpuResources();

        // The processor synchronously waits for the graph result. An unrestricted CPU
        // fallback would therefore turn a shader that is too large for GPU compilation
        // into an application-wide stall. Bound the total pixel-expression work before
        // allocating the target bitmap or compiling large dynamic delegates.
        SetEvaluationStage("checking CPU fallback budget");
        progress?.Report("checking CPU fallback budget");
        var cpuExpressionNodeCount = 0;
        var cpuExpressionDepth = 0;
        for (var i = 0; i < channels.Length; i++)
        {
            if (channels[i].Kind is ExpressionKind.Constant or ExpressionKind.SymbolicConstant)
                continue;

            var remainingNodes = MaxCpuFallbackExpressionNodes - cpuExpressionNodeCount;
            if (remainingNodes <= 0 ||
                !ShaderExpressionCompiler.TryMeasureEvaluationComplexity(
                    channels[i],
                    remainingNodes,
                    MaxCpuFallbackExpressionDepth,
                    out var channelNodeCount,
                    out var channelDepth))
            {
                var reason =
                    $"The expression exceeds the {MaxCpuFallbackExpressionNodes:N0}-node or " +
                    $"{MaxCpuFallbackExpressionDepth:N0}-level safety limit.";
                Debug.WriteLine(
                    $"[ShaderTextureNode] CPU fallback rejected: {reason}; GPU reason={compileError ?? "Direct2D shader creation failed"}.");
                throw new InvalidOperationException(
                    $"GPU shader compilation failed ({compileError ?? "Direct2D shader creation failed"}), " +
                    $"and CPU fallback was rejected. {reason}");
            }

            cpuExpressionNodeCount += channelNodeCount;
            cpuExpressionDepth = Math.Max(cpuExpressionDepth, channelDepth);
        }

        var estimatedNodeEvaluations = (long)width * height * cpuExpressionNodeCount;
        if (estimatedNodeEvaluations > MaxCpuFallbackNodeEvaluations)
        {
            Debug.WriteLine(
                $"[ShaderTextureNode] CPU fallback rejected: estimatedNodeEvaluations={estimatedNodeEvaluations:N0}; " +
                $"limit={MaxCpuFallbackNodeEvaluations:N0}; GPU reason={compileError ?? "Direct2D shader creation failed"}.");
            throw new InvalidOperationException(
                $"GPU shader compilation failed ({compileError ?? "Direct2D shader creation failed"}). " +
                $"CPU fallback would evaluate approximately {estimatedNodeEvaluations:N0} expression nodes " +
                $"({width}x{height}, {cpuExpressionNodeCount:N0} nodes per pixel), exceeding the " +
                $"{MaxCpuFallbackNodeEvaluations:N0}-operation safety limit.");
        }

        Debug.WriteLine(
            $"[ShaderTextureNode] CPU fallback accepted: expressionNodes={cpuExpressionNodeCount}; " +
            $"depth={cpuExpressionDepth}; estimatedNodeEvaluations={estimatedNodeEvaluations:N0}.");

        SetEvaluationStage("rasterizing CPU shader fallback");
        progress?.Report("rasterizing CPU shader fallback");

        // CPU fallback: compile expressions and rasterize independent rows on workers.
        // Return to the captured context only for Direct2D bitmap creation/upload.
        var pixels = new byte[checked(width * height * 4)];
        var cpuTimer = Stopwatch.StartNew();
        long evaluatorCompileMilliseconds = 0;
        long rasterizationMilliseconds = 0;
        await Task.Run(() =>
        {
            var constantChannels = new byte?[channels.Length];
            for (var i = 0; i < channels.Length; i++)
                if (channels[i].Kind is ExpressionKind.Constant or ExpressionKind.SymbolicConstant)
                    constantChannels[i] = EvaluateChannel(channels[i], null);

            var evaluatorCompileTimer = Stopwatch.StartNew();
            var compiledChannels = channels
                .Select(ShaderExpressionCompiler.Compile)
                .ToArray();
            evaluatorCompileMilliseconds = evaluatorCompileTimer.ElapsedMilliseconds;

            var rasterizationTimer = Stopwatch.StartNew();
            Parallel.For(0, height, new ParallelOptions
            {
                MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount - 1, 1, MaxCpuFallbackParallelism)
            }, y =>
            {
                var v = height > 1 ? y / (double)(height - 1) : 0d;
                var variables = new Dictionary<string, double>(StringComparer.Ordinal)
                {
                    ["x"] = 0,
                    ["y"] = v,
                    ["u"] = 0,
                    ["v"] = v
                };

                var offset = y * width * 4;
                for (var x = 0; x < width; x++)
                {
                    var u = width > 1 ? x / (double)(width - 1) : 0d;
                    variables["x"] = variables["u"] = u;

                    var red = constantChannels[0] ?? EvaluateChannel(compiledChannels[0], u, v, variables);
                    var green = constantChannels[1] ?? EvaluateChannel(compiledChannels[1], u, v, variables);
                    var blue = constantChannels[2] ?? EvaluateChannel(compiledChannels[2], u, v, variables);
                    var alpha = constantChannels[3] ?? EvaluateChannel(compiledChannels[3], u, v, variables);

                    pixels[offset++] = Premultiply(blue, alpha);
                    pixels[offset++] = Premultiply(green, alpha);
                    pixels[offset++] = Premultiply(red, alpha);
                    pixels[offset++] = alpha;
                }
            });
            rasterizationMilliseconds = rasterizationTimer.ElapsedMilliseconds;
        });

        if (!await InputsStillMatchAsync(channels, width, height))
        {
            await Calculate();
            return;
        }

        Debug.WriteLine(
            $"[ShaderTextureNode] CPU fallback completed: total={cpuTimer.ElapsedMilliseconds} ms; " +
            $"delegateCompile={evaluatorCompileMilliseconds} ms; pixelEvaluation={rasterizationMilliseconds} ms; " +
            $"size={width}x{height}; nodes={cpuExpressionNodeCount}; reason={compileError ?? "GPU effect unavailable"}.");

        SetEvaluationStage("uploading CPU shader bitmap");
        progress?.Report("uploading CPU shader bitmap");
        ID2D1Bitmap1? bitmap = null;
        try
        {
            var properties = new BitmapProperties1(
                new PixelFormat(Format.B8G8R8A8_UNorm, AlphaMode.Premultiplied),
                96f,
                96f);
            bitmap = dc.CreateBitmap(new SizeI(width, height), IntPtr.Zero, 0, properties);
            bitmap.CopyFromMemory(pixels, width * 4);
            Debug.WriteLine($"[ShaderTextureNode] CPU fallback expression compile/raster/upload: {cpuTimer.ElapsedMilliseconds} ms.");
        }
        catch
        {
            bitmap?.Dispose();
            throw;
        }

        SetEvaluationStage("validating CPU shader output graph");
        progress?.Report("validating shader output graph");
        var centeredBitmap = CenterOrigin(bitmap, width, height);
        _centeredOutputCommandList?.Dispose();
        _centeredOutputCommandList = centeredBitmap;
        _bitmap?.Dispose();
        _bitmap = bitmap;
        _cachedOutput = centeredBitmap;
        CacheInputs(channels, width, height, dc.NativePointer, EvaluationContext.Devices);
        SetOutputWithoutPreview(new ImageWrapper { Image = centeredBitmap }, nameof(Output));
        Debug.WriteLine("[ShaderTextureNode] CPU fallback output published.");
        return;
    }

    private ID2D1Bitmap1 RasterizeGpuOutput(ID2D1Image image, int width, int height)
    {
        if (EvaluationContext is null)
            throw new NullReferenceException(nameof(EvaluationContext));

        var dc = EvaluationContext.Devices.DeviceContext;
        var properties = new BitmapProperties1(
            new PixelFormat(Format.B8G8R8A8_UNorm, AlphaMode.Premultiplied),
            96f,
            96f,
            BitmapOptions.Target);
        var bitmap = dc.CreateBitmap(new SizeI(width, height), IntPtr.Zero, 0, properties);
        var previousTransform = dc.Transform;
        var started = Stopwatch.GetTimestamp();
        try
        {
            using var previousTarget = dc.Target;
            try
            {
                dc.Target = bitmap;
                dc.Transform = System.Numerics.Matrix3x2.Identity;
                dc.BeginDraw();
                try
                {
                    dc.Clear(new Color(0, 0, 0, 0));
                    dc.DrawImage(image, System.Numerics.Vector2.Zero);
                }
                finally
                {
                    dc.EndDraw().CheckError();
                }
            }
            finally
            {
                dc.Transform = previousTransform;
                dc.Target = previousTarget;
            }

            var bounds = dc.GetImageLocalBounds(bitmap);
            if (!float.IsFinite(bounds.Left) ||
                !float.IsFinite(bounds.Top) ||
                !float.IsFinite(bounds.Right) ||
                !float.IsFinite(bounds.Bottom) ||
                bounds.Right <= bounds.Left ||
                bounds.Bottom <= bounds.Top)
                throw new InvalidOperationException(
                    $"The rasterized GPU shader image has invalid bounds: {bounds}.");

            Debug.WriteLine(
                $"[ShaderTextureNode] GPU shader rasterized to bitmap; size={width}x{height}; " +
                $"elapsed={Stopwatch.GetElapsedTime(started).TotalMilliseconds:F0} ms; bounds={bounds}.");
            return bitmap;
        }
        catch
        {
            bitmap.Dispose();
            throw;
        }
    }

    private ID2D1CommandList CenterOrigin(ID2D1Image image, int width, int height)
    {
        if (EvaluationContext is null)
            throw new NullReferenceException(nameof(EvaluationContext));

        var dc = EvaluationContext.Devices.DeviceContext;
        var sourceBounds = dc.GetImageLocalBounds(image);
        if (!float.IsFinite(sourceBounds.Left) ||
            !float.IsFinite(sourceBounds.Top) ||
            !float.IsFinite(sourceBounds.Right) ||
            !float.IsFinite(sourceBounds.Bottom) ||
            sourceBounds.Right <= sourceBounds.Left ||
            sourceBounds.Bottom <= sourceBounds.Top)
            throw new InvalidOperationException(
                $"The shader source image has invalid bounds: {sourceBounds}.");

        var commandList = dc.CreateCommandList();
        var previousTransform = dc.Transform;
        try
        {
            using var previousTarget = dc.Target;
            try
            {
                dc.Target = commandList;
                // Record the translation into a closed command list so downstream YMM
                // processing receives a bounded image boundary rather than a live transform effect.
                dc.Transform = System.Numerics.Matrix3x2.CreateTranslation(
                    -width * 0.5f,
                    -height * 0.5f);
                dc.BeginDraw();
                try
                {
                    dc.DrawImage(image, System.Numerics.Vector2.Zero);
                }
                finally
                {
                    dc.EndDraw().CheckError();
                }
            }
            finally
            {
                dc.Transform = previousTransform;
                dc.Target = previousTarget;
            }

            commandList.Close().CheckError();

            // Validate the graph while the shader node can still fall back to CPU.
            // Otherwise YMM discovers the invalid graph later in TimelineSource.Update.
            var bounds = dc.GetImageLocalBounds(commandList);
            if (!float.IsFinite(bounds.Left) ||
                !float.IsFinite(bounds.Top) ||
                !float.IsFinite(bounds.Right) ||
                !float.IsFinite(bounds.Bottom) ||
                bounds.Right <= bounds.Left ||
                bounds.Bottom <= bounds.Top)
                throw new InvalidOperationException(
                    $"The centered shader image has invalid bounds: {bounds}.");

            Debug.WriteLine(
                $"[ShaderTextureNode] Centered command-list output validated; size={width}x{height}; bounds={bounds}.");
            return commandList;
        }
        catch
        {
            commandList.Dispose();
            throw;
        }
    }

    private async Task<bool> InputsStillMatchAsync(Expression[] channels, int width, int height)
    {
        if (EvaluationContext is null) return false;
        var redTask = GetInputAsync<Expression>(nameof(Red));
        var greenTask = GetInputAsync<Expression>(nameof(Green));
        var blueTask = GetInputAsync<Expression>(nameof(Blue));
        var alphaTask = GetInputAsync<Expression>(nameof(Alpha));
        var widthTask = GetInputAsync<float>(nameof(Width));
        var heightTask = GetInputAsync<float>(nameof(Height));
        await Task.WhenAll(redTask, greenTask, blueTask, alphaTask, widthTask, heightTask);
        var currentWidth = Math.Clamp((int)MathF.Round(float.IsFinite(widthTask.Result) ? widthTask.Result : 128), 1, 512);
        var currentHeight = Math.Clamp((int)MathF.Round(float.IsFinite(heightTask.Result) ? heightTask.Result : 128), 1, 512);
        var currentRed = redTask.Result ?? Expression.Rational(0);
        var currentGreen = greenTask.Result ?? Expression.Rational(0);
        var currentBlue = blueTask.Result ?? Expression.Rational(0);
        var currentAlpha = alphaTask.Result ?? Expression.Rational(1);
        return currentWidth == width && currentHeight == height &&
               Equals(currentRed, channels[0]) &&
               Equals(currentGreen, channels[1]) &&
               Equals(currentBlue, channels[2]) &&
               Equals(currentAlpha, channels[3]);
    }

    private void CacheInputs(Expression[] channels, int width, int height, IntPtr deviceContext, object devices)
    {
        _cachedRed = channels[0];
        _cachedGreen = channels[1];
        _cachedBlue = channels[2];
        _cachedAlpha = channels[3];
        _cachedWidth = width;
        _cachedHeight = height;
        _cachedDeviceContext = deviceContext;
        _cachedDevices = devices;
    }

    private void DisposeGpuResources()
    {
        _centeredOutputCommandList?.Dispose();
        _centeredOutputCommandList = null;
        _gpuRenderedBitmap?.Dispose();
        _gpuRenderedBitmap = null;
        _cachedOutput = null;
        _gpuEffect?.Dispose();
        _gpuEffect = null;
        _gpuInputBitmap?.Dispose();
        _gpuInputBitmap = null;
        _gpuShaderId = Guid.Empty;
        _gpuInputWidth = 0;
        _gpuInputHeight = 0;
        _gpuDevices = null;
        _gpuDeviceContext = IntPtr.Zero;
    }

    private static byte EvaluateChannel(Expression expression, IReadOnlyDictionary<string, double>? variables)
    {
        try
        {
            return ToByte(expression.Evaluate(variables));
        }
        catch (ArithmeticException)
        {
            return 0;
        }
    }

    private static byte EvaluateChannel(
        Func<double, double, double, double, IReadOnlyDictionary<string, double>, double> evaluator,
        double u,
        double v,
        IReadOnlyDictionary<string, double> variables)
    {
        try
        {
            return ToByte(evaluator(u, v, u, v, variables));
        }
        catch (ArithmeticException)
        {
            return 0;
        }
    }

    private static byte ToByte(double value)
    {
        return (byte)Math.Clamp(
            double.IsFinite(value) ? Math.Round(value * 255d) : 0d, 0d, 255d);
    }

    private static byte Premultiply(byte channel, byte alpha)
    {
        return (byte)((channel * alpha + 127) / 255);
    }

    public override void Dispose()
    {
        DisposeGpuResources();
        _bitmap?.Dispose();
        _bitmap = null;
        _cachedOutput = null;
        _cachedRed = _cachedGreen = _cachedBlue = _cachedAlpha = null;
        _cachedDeviceContext = IntPtr.Zero;
        _cachedDevices = null;
        base.Dispose();
    }
}
