using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Logger = SSMP.Logging.Logger;

namespace SSMP.Game.Client.Skin;

// A per-renderer UV stream redirects the existing figure to a painted frame. The
// animation library, source textures, sprite mesh, colliders and flash shader remain shared/unmodified.
[DefaultExecutionOrder(500)]
internal sealed class FacePaint : MonoBehaviour {
    private static readonly int Main = Shader.PropertyToID("_MainTex");
    // Limit GPU storage even for libraries with many oversized smear frames.
    private const int MaxPixels = 4 * 1024 * 1024;
    private int _cachedPixels;
    private readonly Dictionary<(Texture,tk2dSpriteDefinition),Texture2D> _frames = new();
    private readonly Queue<(Texture,tk2dSpriteDefinition)> _order = new();
    private MaterialPropertyBlock _properties = null!;
    private MeshRenderer _renderer = null!;
    private MeshFilter _filter = null!;
    private tk2dSprite _sprite = null!;
    private Mesh? _mapping;
    private Vector2[] _mapped = Array.Empty<Vector2>();
    private MaterialPropertyBlock? _previous;
    private Texture2D? _painted;
    private tk2dSpriteDefinition? _current;
    private byte _id;
    private bool _failed;

    /// <summary>The party outfit currently painted on this figure, or 0 for the vanilla look.</summary>
    public byte OutfitId => _id;

    // Pooled effects can already have been reparented away from this figure.
    public event Action? OutfitCleared;

    public static bool Assign(GameObject player, byte id) {
        var paint = player.GetComponent<FacePaint>();
        if (!PartyOutfits.Contains(id)) {
            if (paint && paint._id != 0) {
                paint.ResetFrames();
                if (id == 0) return true;
            }
            return false;
        }
        if (!player.TryGetComponent<tk2dSprite>(out var sprite) ||
            !player.TryGetComponent<MeshRenderer>(out var renderer) ||
            !player.TryGetComponent<MeshFilter>(out var filter)) return false;
        if (!paint) paint = player.AddComponent<FacePaint>();
        if (paint._id != id) paint.ResetFrames();
        paint._id = id;
        paint._sprite = sprite;
        paint._renderer = renderer;
        paint._filter = filter;
        paint._properties ??= new MaterialPropertyBlock();
        paint.enabled = true;
        paint.LateUpdate();
        return true;
    }

    private void LateUpdate() {
        if (_id == 0 || _failed || !_sprite || !_renderer || !_filter || !isActiveAndEnabled) return;
        try {
            var collection = _sprite.Collection;
            var index = _sprite.spriteId;
            if (!collection || index < 0 || index >= collection.spriteDefinitions.Length) { Restore(); return; }
            var def = collection.spriteDefinitions[index];
            var mesh = _filter.sharedMesh;
            var material = _renderer.sharedMaterial;
            if (def?.uvs == null || def.uvs.Length < 3 || !mesh || mesh.vertexCount != def.uvs.Length || !material ||
                material.mainTexture is not Texture2D atlas || (_renderer.additionalVertexStreams && _renderer.additionalVertexStreams != _mapping)) {
                Restore(); return;
            }
            _renderer.GetPropertyBlock(_properties);
            if (!_painted || _properties.GetTexture(Main) != _painted) {
                _previous ??= new MaterialPropertyBlock();
                _renderer.GetPropertyBlock(_previous);
            }
            if (_current != def || !_painted || _source != atlas) {
                if (!SelectFrame(atlas,def)) { Restore(); return; }
            } else if (_properties.GetTexture(Main) == _painted && _renderer.additionalVertexStreams == _mapping) return;
            _properties.SetTexture(Main,_painted!);
            _renderer.SetPropertyBlock(_properties);
            _renderer.additionalVertexStreams = _mapping;
        } catch (Exception ex) {
            _failed = true;
            Restore();
            Logger.Warn("Could not apply the mask to this figure: " + ex.Message);
        }
    }

    private Texture? _source;
    private bool SelectFrame(Texture2D atlas, tk2dSpriteDefinition def) {
        var uv=def.uvs;
        int x=atlas.width,y=atlas.height,right=0,top=0;
        foreach (var point in uv) {
            int u=Mathf.RoundToInt(point.x*atlas.width), v=Mathf.RoundToInt(point.y*atlas.height);
            x=Mathf.Min(x,u); y=Mathf.Min(y,v); right=Mathf.Max(right,u); top=Mathf.Max(top,v);
        }
        int w=right-x, h=top-y;
        if (x<0 || y<0 || right>atlas.width || top>atlas.height || w<1 || h<1 || w>768 || h>768) return false;
        var key=(atlas,def);
        if (!_frames.TryGetValue(key,out var frame)) {
            // Packed tk2d frames can transpose X and Y. Keep the crescent facing
            // the same way in character space, regardless of atlas layout.
            var across = uv[1] - uv[0];
            var up = uv[2] - uv[0];
            frame=Paint(atlas,x,y,w,h,_id,across.x * up.y < across.y * up.x);
            while (_frames.Count>=72 || _cachedPixels + w*h > MaxPixels) {
                var old=_order.Dequeue();
                _cachedPixels -= _frames[old].width * _frames[old].height;
                Destroy(_frames[old]);
                _frames.Remove(old);
            }
            _cachedPixels += w*h;
            _frames.Add(key,frame);
            _order.Enqueue(key);
        }
        if (!_mapping) _mapping=new Mesh { name="SilkZH face UV" };
        if (_mapping!.vertexCount != uv.Length) {
            _mapping.SetVertexBufferParams(uv.Length,new VertexAttributeDescriptor(VertexAttribute.TexCoord0,VertexAttributeFormat.Float32,2));
        }
        if (_mapped.Length != uv.Length) _mapped = new Vector2[uv.Length];
        for (var i=0;i<uv.Length;i++) _mapped[i]=new Vector2((uv[i].x*atlas.width-x)/w,(uv[i].y*atlas.height-y)/h);
        _mapping.SetVertexBufferData(_mapped,0,0,uv.Length,0,MeshUpdateFlags.DontRecalculateBounds);
        _current=def;
        _source=atlas;
        _painted=frame;
        return true;
    }

    // Sample only the occupied rect, including for non-readable, compressed atlases.
    private static Texture2D Paint(Texture2D source, int x, int y, int w, int h, byte id, bool transposed) {
        var prior=RenderTexture.active;
        var target=RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.ARGB32);
        var frame=new Texture2D(w,h,TextureFormat.RGBA32,false) {
            name=PartyOutfits.Name(id), wrapMode=TextureWrapMode.Clamp, filterMode=source.filterMode
        };
        try {
            Graphics.Blit(source,target,new Vector2((float)w/source.width,(float)h/source.height),
                new Vector2((float)x/source.width,(float)y/source.height));
            RenderTexture.active=target;
            frame.ReadPixels(new Rect(0,0,w,h),0,0,false);
            var bytes=frame.GetRawTextureData();
            MaskDesign.Paint(bytes,w,h,id,transposed);
            frame.LoadRawTextureData(bytes);
            frame.Apply(false,true);
            return frame;
        } catch {
            Destroy(frame);
            throw;
        } finally {
            RenderTexture.active=prior;
            RenderTexture.ReleaseTemporary(target);
        }
    }

    private void Restore() {
        if (_renderer && _painted) {
            if (_renderer.additionalVertexStreams == _mapping) _renderer.additionalVertexStreams=null;
            _renderer.GetPropertyBlock(_properties);
            if (_properties.GetTexture(Main)==_painted) {
                _renderer.SetPropertyBlock(_previous is { isEmpty: false } ? _previous : null);
            }
        }
        _current=null; _painted=null; _source=null; _previous=null;
    }

    private void ResetFrames() {
        OutfitCleared?.Invoke();
        Restore();
        foreach (var texture in _frames.Values) Destroy(texture);
        _frames.Clear();
        _order.Clear();
        _cachedPixels=0;
        if (_mapping) Destroy(_mapping);
        _mapping=null; _id=0; _failed=false;
        enabled=false;
    }

    private void OnDisable() {
        Restore();
        // Remote containers are explicitly assigned on every spawn. Local heroes
        // may be temporarily hidden during transitions and must retain their ID.
        if (_id != 0 && GetComponent<PeerOverlap>()) ResetFrames();
    }
    private void OnDestroy() => ResetFrames();
}
