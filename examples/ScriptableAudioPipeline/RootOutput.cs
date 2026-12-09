using Unity.Burst;
using Unity.IntegerTime;
using UnityEngine;
using UnityEngine.Audio;
using PdPlusPlusSAP;
using Unity.Jobs;
using Unity.Collections;    
using static UnityEngine.Audio.ProcessorInstance;
using Unity.Collections.LowLevel.Unsafe;

public class RootOutput : MonoBehaviour
{
    RootOutputInstance m_RootOutputInstance;

    void Start()
    {
        // Allocate the root output and attach it to the main audio output.
        m_RootOutputInstance = ControlContext.builtIn.AllocateRootOutput(new TestExample.Realtime(), new TestExample.Control());
    }

    void OnDestroy()
    {
        // Detach and destroy the root output.
        ControlContext.builtIn.Destroy(m_RootOutputInstance);
    }
}

/*
This how you could use Pd4Unity with the Root Output interface.  Think of the oscillator
as your audio pipeline.  The main feature of Root Outputs is that it uses the Unity "Jobs"
system which is a custom thread scheduler.  This is supposed to be able to do a lot of
"heavy lifting" in the audio realm. It requires the [NativeDisableUnsafePtrRestriction] 
attribute when any struct from PdPlusPlusSAP is used because it is calling native code. 

I'm still trying to figure out how to use this in regards to best practices with how 
Pd4Unity works.  I think it is mainly designed to access audio samples from other pipelines
like FMOD or Wwise, without having to go through their plugin chicanery. But...still unclear.
 */

namespace TestExample
{
    [BurstCompile(CompileSynchronously = true)]
    struct Realtime : RootOutputInstance.IRealtime
    {
        internal AudioFormat format; // Captured format from Configure.
        internal NativeArray<float> nativeBuffer; // Native backing buffer.
        internal Oscillator osc;
        JobHandle m_Job;


        struct Job : IJob
        {

            public AudioFormat format;
            public NativeArray<float> nativeBuffer;
            [NativeDisableUnsafePtrRestriction]
            public Oscillator oscJob;

            public void Execute()
            {
                // Use `nativeBuffer` as a backing buffer for the temporary channel buffer.
                var buffer = new ChannelBuffer(nativeBuffer, format.channelCount);
            
                for (var frame = 0; frame < buffer.frameCount; frame++)
                {
                    //var s = Mathf.Sin(phase[0] * k_TwoPi);
                    var s = (float)oscJob.perform(300) * .2f;
                    for (var channel = 0; channel < buffer.channelCount; channel++)
                    {
                        buffer[channel, frame] = s;
                    }

                }
            }
        }


        public void Update(UpdatedDataContext context, Pipe pipe) { }

        public JobHandle EarlyProcessing(in RealtimeContext context, Pipe pipe) { return default; }

        public void Process(in RealtimeContext context, Pipe pipe, JobHandle input)
        {
            m_Job = new Job
            {
                format = format,
                nativeBuffer = nativeBuffer,
                oscJob = osc
            }.Schedule(input);
        }

        public void EndProcessing(in RealtimeContext context, Pipe pipe, ChannelBuffer output)
        {
            // Wait for the job to finish.
            m_Job.Complete();

            // Copy from the temp buffer to the output buffer.
            var buffer = new ChannelBuffer(nativeBuffer, format.channelCount);

            // Assumes format/channel layout matches `output`. If not, convert/mix here.
            for (var frame = 0; frame < output.frameCount; frame++)
            {
                for (var channel = 0; channel < output.channelCount; channel++)
                {
                    output[channel, frame] = buffer[channel, frame];
                }
            }
        }

        public void RemovedFromProcessing()
        {
            // We'll dispose `nativeBuffer` in `Control.Dispose` or when we reconfigure.
        }
    }//reatlime


    struct Control : RootOutputInstance.IControl<Realtime>
    {
        public void Dispose(ControlContext context, ref Realtime realtime)
        { 
            realtime.nativeBuffer.Dispose();
            realtime.osc.Dispose();
        }

        public void Update(ControlContext context, Pipe pipe) { }

        public Response OnMessage(ControlContext context, Pipe pipe, Message message)
        {
            return Response.Unhandled;
        }

        public JobHandle Configure(ControlContext context, ref Realtime realtime, in AudioFormat format)
        {
            realtime.format = format;

            // (Re)allocate the temp buffer.

            if (realtime.nativeBuffer.IsCreated)
            {
                realtime.nativeBuffer.Dispose();
                realtime.osc.Dispose();
            }

            realtime.nativeBuffer = new NativeArray<float>(format.bufferFrameCount * format.channelCount, Allocator.Persistent);
            realtime.osc.Create();
            return default;
        }
    }//control

}//namespace
