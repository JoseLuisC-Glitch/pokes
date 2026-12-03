using System;
using System.Collections.Generic;
using System.Linq;
using HavenSoft.HexManiac.Core.Models.Runs.Sprites;
using HavenSoft.HexManiac.Core.ViewModels.Images;

namespace HavenSoft.HexManiac.Core.Models.PokemonAnimations;

/// <summary>
/// How the front animation of a species looks in the game, rendered once as a list of pictures with the time each one is shown.
/// The last picture is the resting pose and is held for the idle time, so a player can simply loop the list.
/// </summary>
public class PokemonAnimationTimeline
{
	public const int DefaultCanvasSize = 96;

	public IReadOnlyList<IPixelViewModel> Frames { get; }

	/// <summary>How long each of <see cref="P:HavenSoft.HexManiac.Core.Models.PokemonAnimations.PokemonAnimationTimeline.Frames" /> is shown, in milliseconds. The last entry includes the idle time.</summary>
	public IReadOnlyList<int> DurationsMs { get; }

	public int CanvasSize { get; }

	/// <summary>The number of game frames (1/60 s) the animation takes, not counting the idle time.</summary>
	public int GameFrames { get; }

	/// <summary>The movement id that was simulated (frontAnimId).</summary>
	public int AnimId { get; }

	/// <summary>False if the game would read outside of its sine table, or the movement id is unknown: the preview then guesses.</summary>
	public bool IsFaithful { get; }

	/// <summary>An estimate of the memory the pictures need.</summary>
	public long ApproximateBytes { get; }

	public int TotalMilliseconds { get; }

	private PokemonAnimationTimeline(List<IPixelViewModel> frames, List<int> durations, int canvasSize, int gameFrames, int animId, bool faithful, long bytes)
	{
		Frames = frames;
		DurationsMs = durations;
		CanvasSize = canvasSize;
		GameFrames = gameFrames;
		AnimId = animId;
		IsFaithful = faithful;
		ApproximateBytes = bytes;
		TotalMilliseconds = durations.Sum();
	}

	/// <summary>
	/// Renders the front animation of a species with its normal palette, with the sprite's transparent colour left transparent
	/// (so the pictures can be drawn over anything), followed by a still picture held for idleMilliseconds.
	/// </summary>
	public static bool TryBuild(IDataModel model, int speciesIndex, int canvasSize, int idleMilliseconds, out PokemonAnimationTimeline timeline)
	{
		return TryBuild(model, speciesIndex, canvasSize, idleMilliseconds, opaque: false, null, out timeline);
	}

	/// <param name="opaque">True: transparent pixels show the palette's first colour (like the sprite editor does). False: they use <see cref="P:HavenSoft.HexManiac.Core.ViewModels.Images.IPixelViewModel.Transparent" />.</param>
	/// <param name="hmaPaletteOverride">Draw with these colours instead of the species' normal palette (the shiny palette, for example). In HexManiac's colour order.</param>
	public static bool TryBuild(IDataModel model, int speciesIndex, int canvasSize, int idleMilliseconds, bool opaque, IReadOnlyList<short> hmaPaletteOverride, out PokemonAnimationTimeline timeline)
	{
		timeline = null;
		if (model == null)
		{
			return false;
		}
		PokemonAnimationSource source;
		try
		{
			source = PokemonAnimationSource.Read(model, speciesIndex, hmaPaletteOverride);
		}
		catch (Exception ex) when (ex is NotImplementedException || ex is InvalidOperationException || ex is ArgumentException || ex is IndexOutOfRangeException)
		{
			return false;
		}
		if (source == null)
		{
			return false;
		}
		timeline = Build(source, canvasSize, idleMilliseconds, opaque);
		return timeline != null;
	}

	public static PokemonAnimationTimeline Build(PokemonAnimationSource source, int canvasSize, int idleMilliseconds, bool opaque)
	{
		return Build(PokemonAnimationEngine.Simulate(new PokemonAnimationRequest
		{
			AnimId = source.AnimId,
			Delay = source.Delay,
			FrameCommands = source.Frames,
			Palette = source.Palette
		}), source.Images, source.AnimId, canvasSize, idleMilliseconds, opaque);
	}

	public static PokemonAnimationTimeline Build(PokemonAnimationSimulation simulation, byte[][] images, int animId, int canvasSize, int idleMilliseconds, bool opaque)
	{
		canvasSize = Math.Max(64, Math.Min(256, canvasSize));
		short[][] palettes = simulation.Palettes.Select(ToHmaPalette).ToArray();
		short backdrop = (opaque ? palettes[0][0] : ChooseTransparentColor(palettes));
		Dictionary<AnimFrameState, IPixelViewModel> cache = new Dictionary<AnimFrameState, IPixelViewModel>();
		List<IPixelViewModel> frames = new List<IPixelViewModel>();
		List<int> durations = new List<int>();
		AnimFrameState lastState = default;
		IPixelViewModel lastFrame = null;
		int runLength = 0;
		int startFrame = 0;
		long bytes = 0L;
		for (int i = 0; i < simulation.Frames.Length; i++)
		{
			AnimFrameState state = simulation.Frames[i];
			if (i > 0 && state.Equals(lastState))
			{
				runLength++;
				continue;
			}
			if (i > 0)
			{
				Flush(i);
			}
			startFrame = i;
			runLength = 1;
			lastState = state;
			if (!cache.TryGetValue(state, out lastFrame))
			{
				short[] pixels = PokemonAnimationRenderer.Render(state, images, palettes[state.Palette], backdrop, opaque, canvasSize);
				lastFrame = (cache[state] = new ReadonlyPixelViewModel(canvasSize, canvasSize, pixels, (short)(opaque ? (-1) : backdrop)));
				bytes += (long)pixels.Length * 2L;
			}
			frames.Add(lastFrame);
		}
		if (simulation.Frames.Length != 0)
		{
			Flush(simulation.Frames.Length);
		}
		if (frames.Count == 0)
		{
			short[] still = PokemonAnimationRenderer.Render(new AnimFrameState(0, 0, 0, -32, -32, 1, 256, 0, 0, 256, invisible: false, hFlip: false, vFlip: false, 0), images, palettes[0], backdrop, opaque, canvasSize);
			frames.Add(new ReadonlyPixelViewModel(canvasSize, canvasSize, still, (short)(opaque ? (-1) : backdrop)));
			durations.Add(0);
		}
		durations[durations.Count - 1] += Math.Max(0, idleMilliseconds);
		return new PokemonAnimationTimeline(frames, durations, canvasSize, simulation.Frames.Length, animId, simulation.OutOfRangeSineReads == 0 && !simulation.UnknownAnimId && !simulation.Faulted && !simulation.HitFrameLimit, bytes);
		void Flush(int endFrame)
		{
			durations.Add(ToMilliseconds(endFrame) - ToMilliseconds(startFrame));
		}
	}

	private static int ToMilliseconds(int gameFrames)
	{
		return (int)Math.Round((double)gameFrames * 1000.0 / 60.0, MidpointRounding.AwayFromZero);
	}

	private static short[] ToHmaPalette(ushort[] gba)
	{
		short[] result = new short[16];
		for (int i = 0; i < 16; i++)
		{
			result[i] = PaletteRun.FlipColorChannels((short)gba[i]);
		}
		return result;
	}

	/// <summary>A colour no palette of the animation contains, so it can mark transparent pixels.</summary>
	private static short ChooseTransparentColor(short[][] palettes)
	{
		HashSet<short> used = new HashSet<short>();
		foreach (short[] array in palettes)
		{
			foreach (short color in array)
			{
				used.Add(color);
			}
		}
		for (int candidate = 31775; candidate > 0; candidate--)
		{
			if (!used.Contains((short)candidate))
			{
				return (short)candidate;
			}
		}
		return 31775;
	}
}
