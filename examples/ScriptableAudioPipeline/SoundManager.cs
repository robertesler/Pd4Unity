//The IAudioGenerator is only available in Unity 6000.3 or newer. 
#if UNITY_6000_3_OR_NEWER
using GLTFast;
using Unity.Burst;
using Unity.Collections;
using Unity.IntegerTime;
using UnityEngine;
using UnityEngine.Audio;
using static UnityEngine.Audio.ProcessorInstance;
public class SoundManager : MonoBehaviour, IAudioGenerator
{
    private AudioSource m_AudioSource;
    public float WindFrequency = .25F; //add as many more as you need
    public float RainIntensity = 50; 
    public float WindGain = 0.5F;
    public float RainGain = 0.5F;
    private SoundEffects.parameters parameters;
    public bool isFinite => false;
    public bool isRealtime => false;
    public DiscreteTime? length => null;

    //Then we pass music to the Realtime struct.
    public GeneratorInstance CreateInstance(
        ControlContext context,
        AudioFormat? nestedConfiguration,
        CreationParameters creationParameters)
        => context.AllocateGenerator(new SoundManagerNamespace.Realtime(), new SoundManagerNamespace.Control());

    private void Awake()
    {
        // Expects an AudioSource on the same GameObject.
        m_AudioSource = GetComponent<AudioSource>();
    }

    private void Update()
    {
        // Access the instance via the AudioSource.
        var instance = m_AudioSource.generatorInstance;

        // Guard the handle: instance may be missing or have been destroyed, if the audio source was stopped elsewhere.
        if (!ControlContext.builtIn.Exists(instance))
            return;

        /*********************
        Here we set our control variables, and send them to the Realtime struct via a message.
        These should match the variables in the SoundEffects.parameters struct, and the public variables in this class.
        **********************/
        parameters.rainIntensity = RainIntensity;
        parameters.windIntensity = WindFrequency;
        parameters.rainGain = RainGain;
        parameters.windGain = WindGain;
        var message = new SoundManagerEvents(parameters); // Pass a single float value

        // Send frequency change to the control side.
        ControlContext.builtIn.SendMessage(instance, ref message);
    }
}

public readonly struct SoundManagerEvents
    {
        /**********************
        TO make this simple we just pass
        the parameters struct from SoundEffects to the Realtime struct.
        ***********************/
        public readonly SoundEffects.parameters parameters;
        public SoundManagerEvents(SoundEffects.parameters p)
        {
            this.parameters = p;
        } 
    }

namespace SoundManagerNamespace
{
    [BurstCompile(CompileSynchronously = true)]
    struct Realtime : GeneratorInstance.IRealtime
    {
        /**********************
        Declare all of your variables needed here.
        ***********************/
        internal SoundEffects.parameters parameters;
        internal bool init;//This is used to ensure that the SoundEffects struct is only created once.
        internal SoundEffects sounds;

        /**
        Leave these as is, required by the IRealtime interface.
        **/
        public bool isFinite => false;
        public bool isRealtime => false;
        public DiscreteTime? length => null;

        public void Update(UpdatedDataContext context, Pipe pipe)
        {
            // Iterate over all available events (newer overwrite older).
            foreach (var element in pipe.GetAvailableData(context))
            {
                if (element.TryGetData(out SoundManagerEvents evt))
                {
                    /**********************
                    For every control variable, update here
                    ***********************/
                    parameters = evt.parameters;
                }
            }
        }

        public void Dispose()
        {
           sounds.Dispose();
        }

        public GeneratorInstance.Result Process(
            in RealtimeContext context,
            Pipe pipe,
            ChannelBuffer buffer,
            GeneratorInstance.Arguments args)
        {
            /**********************
            Here we create our SoundEffects struct once, which contains all of our DSP code.
            **********************/
             if(!init)
            {
                sounds.Create();
                init = true;
            }

            /************************************
            Set our control variables outside the loop.
            You can add as many getter/setter functions as needed. 
            *************************************/
            sounds.setParameters(parameters);
            for (int frame = 0; frame < buffer.frameCount; frame++)
            {
                double[] output = sounds.perform();
                for (int ch = 0; ch < buffer.channelCount; ch++)
                    buffer[ch, frame] = (float)output[ch];
            }

            return buffer.frameCount;
        }
    }

    /*******************************
    All of this is boilerplate, and needs no alteration
    ********************************/

    struct Control : GeneratorInstance.IControl<Realtime>
    {
        public void Dispose(ControlContext context, ref Realtime realtime)
        {

            realtime.Dispose();//Dispose of the Realtime instance when the control side is disposed
        }

        public void Update(ControlContext context, Pipe pipe) { }

        public Response OnMessage(ControlContext context, Pipe pipe, Message message)
        {
            if (message.Is<SoundManagerEvents>())
            {
                pipe.SendData(context, message.Get<SoundManagerEvents>());

                return Response.Handled;
            }

            return Response.Unhandled;
        }

        public void Configure(
            ControlContext context,
            ref Realtime realtime,
            in AudioFormat format,
            out GeneratorInstance.Setup setup,
            ref GeneratorInstance.Properties properties)
        {
            setup = new GeneratorInstance.Setup(AudioSpeakerMode.Stereo, format.sampleRate);
        }
    }
}//namespace
#endif

