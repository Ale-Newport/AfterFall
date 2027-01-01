// Fixed work at 60 Hz with one command buffer in flight. This separate process
// has no window, does not capture the game and never submits catch-up frames.
#import <Foundation/Foundation.h>
#import <Metal/Metal.h>
#include <chrono>
#include <cstdio>
#include <cstdlib>
#include <thread>
#include <unistd.h>

static NSString *const source = @R"metal(
#include <metal_stdlib>
using namespace metal;
vertex float4 fill(uint i [[vertex_id]]) {
    return float4(i == 1 ? 3 : -1, i == 2 ? 3 : -1, 0, 1);
}
fragment float4 shade(float4 pixel [[position]], constant uint &steps [[buffer(0)]]) {
    float4 value = fract(pixel.xyxy * float4(.31, .12, .17, .29));
    for (uint i = 0; i < steps; ++i)
        value = fract(value * value.wxyz + sin(value.yzwx + 0.075f));
    return value;
}
)metal";

int main(int argc, char **argv) {
    @autoreleasepool {
        if (argc != 3) return 2;
        const int steps = atoi(argv[1]), seconds = atoi(argv[2]);
        if (steps < 1 || steps > 512 || seconds < 1 || seconds > 1200) return 2;
        const pid_t parent = getppid();
        id<MTLDevice> gpu = MTLCreateSystemDefaultDevice();
        id<MTLCommandQueue> queue = [gpu newCommandQueue];
        NSError *error = nil;
        id<MTLLibrary> lib = [gpu newLibraryWithSource:source options:nil error:&error];
        if (!lib) { NSLog(@"Metal library failed %@", error); return 1; }
        MTLRenderPipelineDescriptor *pipeline = [MTLRenderPipelineDescriptor new];
        pipeline.vertexFunction = [lib newFunctionWithName:@"fill"];
        pipeline.fragmentFunction = [lib newFunctionWithName:@"shade"];
        pipeline.colorAttachments[0].pixelFormat = MTLPixelFormatRGBA8Unorm;
        id<MTLRenderPipelineState> state = [gpu newRenderPipelineStateWithDescriptor:pipeline error:&error];
        if (!state) { NSLog(@"Metal pipeline failed %@", error); return 1; }
        MTLTextureDescriptor *spec = [MTLTextureDescriptor texture2DDescriptorWithPixelFormat:MTLPixelFormatRGBA8Unorm
            width:1920 height:1080 mipmapped:NO];
        spec.storageMode = MTLStorageModePrivate;
        spec.usage = MTLTextureUsageRenderTarget;
        MTLRenderPassDescriptor *pass = [MTLRenderPassDescriptor renderPassDescriptor];
        pass.colorAttachments[0].texture = [gpu newTextureWithDescriptor:spec];
        pass.colorAttachments[0].loadAction = MTLLoadActionDontCare;
        pass.colorAttachments[0].storeAction = MTLStoreActionStore;
        if (!queue || !pass.colorAttachments[0].texture) return 1;
        using Clock = std::chrono::steady_clock;
        const auto start = Clock::now();
        auto next = start;
        int frames = 0, report = 1;
        double gpuTime = 0;
        puts("Elapsed_s Passes GPU_interval_ms");
        fflush(stdout);
        while (getppid() == parent && Clock::now() - start < std::chrono::seconds(seconds)) {
            @autoreleasepool {
                id<MTLCommandBuffer> buffer = [queue commandBuffer];
                id<MTLRenderCommandEncoder> encoder = [buffer renderCommandEncoderWithDescriptor:pass];
                [encoder setRenderPipelineState:state];
                [encoder setFragmentBytes:&steps length:sizeof(steps) atIndex:0];
                [encoder drawPrimitives:MTLPrimitiveTypeTriangle vertexStart:0 vertexCount:3];
                [encoder endEncoding];
                [buffer commit];
                [buffer waitUntilCompleted];
                if (buffer.status != MTLCommandBufferStatusCompleted) return 1;
                gpuTime += (buffer.GPUEndTime - buffer.GPUStartTime) * 1000;
                ++frames;
            }
            auto now = Clock::now();
            double elapsed = std::chrono::duration<double>(now - start).count();
            if (elapsed >= report) {
                printf("%.3f %d %.2f\n", elapsed, frames, gpuTime);
                fflush(stdout);
                ++report;
                frames = 0;
                gpuTime = 0;
            }
            next += std::chrono::nanoseconds(16666667);
            if (next < now) next = now;
            std::this_thread::sleep_until(next);
        }
    }
}
