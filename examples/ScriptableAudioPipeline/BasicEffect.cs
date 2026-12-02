//The EffectInstance is only available in 6.7
#if UNITY_6000_7_OR_NEWER
using Unity.Burst;
using Unity.IntegerTime;
using UnityEngine;
using UnityEngine.Audio;
using PdPlusPlusSAP;
using static UnityEngine.Audio.ProcessorInstance;

public class BasicEffect : MonoBehaviour, IAudioEffect
{
    private AudioSource m_AudioSource;

    [Range(200f, 800f)]
    public float gain = 400f;
    private RingMod ringMod;

    private float m_PreviousGain;

    public EffectInstance CreateInstance(
        ControlContext context,
        AudioFormat? nestedFormat,
        EffectInstance.CreationParameters creationParameters)
    {
        // Seed the real-time part with the serialized gain value.
        return context.AllocateEffect(new TestEffect.Realtime(ringMod, gain), new TestEffect.Control(), nestedFormat, creationParameters);
    }

    private void Awake()
    {
        // Expects an AudioSource on the same GameObject.
        m_AudioSource = GetComponent<AudioSource>();
        m_PreviousGain = gain;
    }

    private void Update()
    {
        // Early out if unchanged (use Approximately to avoid redundant updates).
        if (Mathf.Approximately(gain, m_PreviousGain))
            return;

        // Access the instance via the AudioSource.
        var instance = m_AudioSource.GetEffectInstance(this);

        // Guard the handle: the instance may be missing or have been destroyed.
        if (!ControlContext.builtIn.Exists(instance))
            return;

        var message = new GainEvent(gain);

        // Send the gain change to the control side.
        ControlContext.builtIn.SendMessage(instance, ref message);
        m_PreviousGain = gain;
    }
}

// Small value-type message for the pipe.
readonly struct GainEvent
{
    public readonly float value;
    public GainEvent(float value) => this.value = value;
}

struct RingMod
{
    private Oscillator osc1;
    private Oscillator osc2;
    public double frequency;

    public void Create()
    {
        frequency = 400;
        osc1.Create();
        osc2.Create();
    }

    public void Dispose()
    {
        osc1.Dispose();
        osc2.Dispose();
    }

    public void setFrequency(double f)
    {
        frequency = f;
    }

    public float perform(float input)
    {
        return input * (float)osc1.perform(frequency) * (float)osc2.perform(frequency * .5) * .5f;
    }
}

namespace TestEffect
{

    [BurstCompile(CompileSynchronously = true)]
    struct Realtime : EffectInstance.IRealtime
    {
        internal float gain; // Linear gain, set from control messages.
        internal RingMod RingMod;

        public void Update(UpdatedDataContext context, Pipe pipe)
        {
            // Iterate over all available events (newer overwrite older).
            foreach (var element in pipe.GetAvailableData(context))
            {
                if (element.TryGetData(out GainEvent evt))
                {
                    gain = evt.value;
                }

                // Ignore other message types gracefully.
            }
        }

        public Realtime(RingMod r, float g)
        {
            gain = g;
            RingMod = r;
            RingMod.Create();
        }

        public void Dispose()
        {
            RingMod.Dispose();
        }

        public EffectInstance.Result Process(
            in RealtimeContext context,
            ChannelBuffer inputBuffer,
            ChannelBuffer outputBuffer,
            EffectInstance.Arguments args)
        {
            RingMod.setFrequency(gain);
            for (int frame = 0; frame < inputBuffer.frameCount; frame++)
            {
                for (int ch = 0; ch < inputBuffer.channelCount; ch++)
                    outputBuffer[ch, frame] = RingMod.perform(inputBuffer[ch, frame]);
            }

            return default;
        }
    }

    struct Control : EffectInstance.IControl<Realtime>
    {
        public void Dispose(ControlContext context, ref Realtime realtime) { realtime.Dispose(); }

        public void Update(ControlContext context, Pipe pipe) { }

        public Response OnMessage(ControlContext context, Pipe pipe, Message message)
        {
            if (message.Is<GainEvent>())
            {
                // Forward the gain change to the real-time part.
                pipe.SendData(context, message.Get<GainEvent>());

                return Response.Handled;
            }

            return Response.Unhandled;
        }

        public void Configure(
            ControlContext context,
            ref Realtime realtime,
            in AudioConfiguration configuration,
            out EffectInstance.Setup setup)
        {
            setup = default;
        }
    }
}//namespace
#endif



