#define WIN32_LEAN_AND_MEAN
#define NOMINMAX
#include <windows.h>
#include <d3d11.h>
#include <wrl/client.h>
#include <algorithm>
#include <memory>
#include <cstring>
#include "vs.h"
#include "field.h"
#include "ascii.h"
using Microsoft::WRL::ComPtr;

namespace {
void check(HRESULT hr) { if (FAILED(hr)) throw hr; }
struct Surface {
    ComPtr<ID3D11Texture2D> texture;
    ComPtr<ID3D11RenderTargetView> target;
    ComPtr<ID3D11ShaderResourceView> view;
    UINT width=0, height=0;
    void resize(ID3D11Device* dev, UINT w, UINT h, DXGI_FORMAT format, UINT flags) {
        if(width==w && height==h) return;
        *this=Surface{};
        D3D11_TEXTURE2D_DESC t{};
        t.Width=w; t.Height=h; t.MipLevels=1; t.ArraySize=1; t.Format=format;
        t.SampleDesc.Count=1; t.BindFlags=flags;
        if(!flags) { t.Usage=D3D11_USAGE_STAGING; t.CPUAccessFlags=D3D11_CPU_ACCESS_READ; }
        check(dev->CreateTexture2D(&t,nullptr,&texture));
        if(flags&D3D11_BIND_RENDER_TARGET) check(dev->CreateRenderTargetView(texture.Get(),nullptr,&target));
        if(flags&D3D11_BIND_SHADER_RESOURCE) check(dev->CreateShaderResourceView(texture.Get(),nullptr,&view));
        width=w; height=h;
    }
};
class Renderer {
    ComPtr<ID3D11Device> dev;
    ComPtr<ID3D11DeviceContext> ctx;
    ComPtr<IDXGISwapChain> swap;
    ComPtr<ID3D11VertexShader> vs;
    ComPtr<ID3D11PixelShader> field,ascii;
    ComPtr<ID3D11SamplerState> filter;
    ComPtr<ID3D11Buffer> constants;
    Surface atlas,screen,grid,smallGrid;
    struct Capture { Surface image, staging; };
    // Small panel previews and full-size captures may alternate each frame.
    Capture captures[2];
    static constexpr DXGI_FORMAT color=DXGI_FORMAT_B8G8R8A8_UNORM;
    void pass(Surface& target, ID3D11PixelShader* ps) {
        D3D11_VIEWPORT vp{0,0,float(target.width),float(target.height),0,1};
        ctx->RSSetViewports(1,&vp);
        ctx->OMSetRenderTargets(1,target.target.GetAddressOf(),nullptr);
        ctx->PSSetShader(ps,nullptr,0);
        ctx->Draw(3,0);
        ctx->OMSetRenderTargets(0,nullptr,nullptr);
    }
public:
    Renderer(HWND hwnd, bool software) {
        D3D_FEATURE_LEVEL level=D3D_FEATURE_LEVEL_11_0;
        check(D3D11CreateDevice(nullptr,software?D3D_DRIVER_TYPE_WARP:D3D_DRIVER_TYPE_HARDWARE,
              nullptr,D3D11_CREATE_DEVICE_BGRA_SUPPORT,&level,1,D3D11_SDK_VERSION,&dev,nullptr,&ctx));
        if(hwnd) {
            ComPtr<IDXGIDevice> dx; ComPtr<IDXGIAdapter> adapter; ComPtr<IDXGIFactory> factory;
            check(dev.As(&dx)); check(dx->GetAdapter(&adapter)); check(adapter->GetParent(IID_PPV_ARGS(&factory)));
            DXGI_SWAP_CHAIN_DESC desc{};
            desc.BufferCount=2; desc.BufferDesc.Format=color; desc.BufferDesc.Width=64; desc.BufferDesc.Height=64;
            desc.BufferUsage=DXGI_USAGE_RENDER_TARGET_OUTPUT;
            desc.OutputWindow=hwnd; desc.SampleDesc.Count=1; desc.Windowed=TRUE;
            desc.SwapEffect=DXGI_SWAP_EFFECT_FLIP_DISCARD;
            check(factory->CreateSwapChain(dev.Get(),&desc,&swap));
            factory->MakeWindowAssociation(hwnd,DXGI_MWA_NO_ALT_ENTER);
        }
        check(dev->CreateVertexShader(code_vs,sizeof(code_vs),nullptr,&vs));
        check(dev->CreatePixelShader(code_field,sizeof(code_field),nullptr,&field));
        check(dev->CreatePixelShader(code_ascii,sizeof(code_ascii),nullptr,&ascii));
        D3D11_BUFFER_DESC b{}; b.ByteWidth=12*16; b.BindFlags=D3D11_BIND_CONSTANT_BUFFER;
        check(dev->CreateBuffer(&b,nullptr,&constants));
        D3D11_SAMPLER_DESC samp{}; samp.Filter=D3D11_FILTER_MIN_MAG_LINEAR_MIP_POINT;
        samp.AddressU=samp.AddressV=samp.AddressW=D3D11_TEXTURE_ADDRESS_CLAMP;
        samp.MaxLOD=D3D11_FLOAT32_MAX; samp.ComparisonFunc=D3D11_COMPARISON_NEVER;
        check(dev->CreateSamplerState(&samp,&filter));
        ctx->PSSetSamplers(0,1,filter.GetAddressOf());
        ctx->PSSetConstantBuffers(0,1,constants.GetAddressOf());
        ctx->IASetPrimitiveTopology(D3D11_PRIMITIVE_TOPOLOGY_TRIANGLELIST);
        ctx->VSSetShader(vs.Get(),nullptr,0);
    }
    void font(const BYTE* data,UINT w,UINT h) {
        atlas.resize(dev.Get(),w,h,DXGI_FORMAT_R8_UNORM,D3D11_BIND_SHADER_RESOURCE);
        ctx->UpdateSubresource(atlas.texture.Get(),0,nullptr,data,w,0);
    }
    HRESULT draw(const float* scene,UINT sync,BYTE* pixels) {
        UINT w=UINT(scene[0]),h=UINT(scene[1]);
        if(!atlas.view || (!pixels&&!swap)) return E_INVALIDARG;
        const bool isPreview=pixels&&w<=800;
        auto& preview=captures[isPreview].image;
        auto& readback=captures[isPreview].staging;
        if(pixels) {
            preview.resize(dev.Get(),w,h,color,D3D11_BIND_RENDER_TARGET);
            readback.resize(dev.Get(),w,h,color,0);
        } else if(screen.width!=w || screen.height!=h) {
            screen=Surface{};
            check(swap->ResizeBuffers(0,w,h,color,0));
            check(swap->GetBuffer(0,IID_PPV_ARGS(&screen.texture)));
            check(dev->CreateRenderTargetView(screen.texture.Get(),nullptr,&screen.target));
            screen.width=w; screen.height=h;
        }
        auto& fieldGrid=isPreview?smallGrid:grid;
        fieldGrid.resize(dev.Get(),UINT(scene[2]),UINT(scene[3]),DXGI_FORMAT_R16G16B16A16_FLOAT,
                    D3D11_BIND_RENDER_TARGET|D3D11_BIND_SHADER_RESOURCE);
        ctx->UpdateSubresource(constants.Get(),0,nullptr,scene,0,0);
        pass(fieldGrid,field.Get());
        ID3D11ShaderResourceView* textures[]={fieldGrid.view.Get(),atlas.view.Get()};
        ctx->PSSetShaderResources(0,2,textures);
        pass(pixels?preview:screen,ascii.Get());
        ID3D11ShaderResourceView* empty[]={nullptr,nullptr}; ctx->PSSetShaderResources(0,2,empty);
        if(!pixels) return swap->Present(sync,0);
        ctx->CopyResource(readback.texture.Get(),preview.texture.Get());
        D3D11_MAPPED_SUBRESOURCE map{};
        check(ctx->Map(readback.texture.Get(),0,D3D11_MAP_READ,0,&map));
        for(UINT y=0;y<h;++y) std::memcpy(pixels+size_t(w)*4*y,static_cast<BYTE*>(map.pData)+size_t(map.RowPitch)*y,w*4);
        ctx->Unmap(readback.texture.Get(),0);
        return S_OK;
    }
};
}
#define API extern "C" __declspec(dllexport)
API Renderer* CreateEye(HWND hwnd,int software) noexcept {
    try {return new Renderer(hwnd,software!=0);} catch(...) {return nullptr;}
}
API void DestroyEye(Renderer* r) noexcept { delete r; }
API HRESULT SetAtlas(Renderer* r,const BYTE* data,UINT w,UINT h) noexcept {
    try {r->font(data,w,h); return S_OK;} catch(HRESULT hr){return hr;} catch(...){return E_FAIL;}
}
API HRESULT DrawEye(Renderer* r,const float* scene,UINT sync,BYTE* pixels) noexcept {
    try {return r->draw(scene,sync,pixels);} catch(HRESULT hr){return hr;} catch(...){return E_FAIL;}
}

