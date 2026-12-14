using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace EcoDron.Narrativa
{
    // Presentador independiente. El llamador conserva el control de niveles y guardado.
    public sealed class EcoDronStoryHUD : MonoBehaviour
    {
        static EcoDronStoryHUD active;
        public static bool IsPlaying => active != null;
        static readonly Color32 Panel = new Color32(8,26,38,228);
        static readonly Color32 Accent = new Color32(114,232,225,255);
        static readonly Color32 Dim = new Color32(172,199,210,255);
        static readonly Color32 Go = new Color32(30,180,110,255);
        EcoDronStoryCatalog catalog;
        StoryStep[] steps;
        Action<bool> onClosed;
        Sprite round;
        Texture2D texture;
        RectTransform stage,dialog,skip;
        Image bg,left,right,projection,a,b,veil;
        TextMeshProUGUI text,speaker,counter,title,caption;
        int index,total,startFrame,lastInput=-1;
        bool closing,typing,reveal;
        StoryInputScope input;
        Rect lastSafeArea;

        // true = reproducción iniciada. onEnd recibe true al omitir, false al terminar.
        // Si devuelve false, no hubo reproducción ni se llamará a onEnd.
        public static bool TryPlay(int sceneId, Action<bool> onEnd)
        {
            var events = EventSystem.current;
            if (IsPlaying || !events || !events.isActiveAndEnabled) return false;
            try
            {
                var db = Resources.Load<EcoDronStoryCatalog>("EcoDronStoryCatalog");
                if (!db || !db.TryGetScene(sceneId, out var scene)) return false;
                var go = new GameObject("EcoDron_StoryHUD", typeof(RectTransform), typeof(Canvas),
                    typeof(CanvasScaler), typeof(GraphicRaycaster));
                active = go.AddComponent<EcoDronStoryHUD>();
                active.catalog = db;
                active.steps = scene.pasos;
                active.total = Array.FindAll(scene.pasos, p => !string.IsNullOrEmpty(p.voz)).Length;
                active.onClosed = onEnd;
                active.startFrame = Time.frameCount;
                active.input = new StoryInputScope(events);
                active.input.Suspend(go);
                active.Build();
                active.Draw();
                return true;
            }
            catch (Exception error)
            {
                Debug.LogException(error);
                if (active) active.Close();
                return false;
            }
        }

        static RectTransform RectAt(Transform parent,string label,float x,float y,float w,float h)
        {
            var rt = new GameObject(label,typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent,false);
            rt.anchorMin = new Vector2(x/1920f,1f-(y+h)/1080f);
            rt.anchorMax = new Vector2((x+w)/1920f,1f-y/1080f);
            rt.offsetMin=rt.offsetMax=Vector2.zero;
            return rt;
        }
        static Image Paint(RectTransform rt,Color color,Sprite sprite=null)
        {
            var img=rt.gameObject.AddComponent<Image>();
            img.sprite=sprite; img.color=color; img.raycastTarget=false;
            if(sprite) img.type=Image.Type.Sliced;
            return img;
        }
        Image Art(string key,float x,float y,float w,float h)
        {
            var img=Paint(RectAt(stage,key,x,y,w,h),Color.white);
            img.preserveAspect=true;
            return img;
        }
        void Set(Image img,string key,bool dim=false)
        {
            img.sprite=catalog.Get(key);
            img.enabled=img.sprite!=null;
            img.color=dim?new Color(.74f,.74f,.74f,1):Color.white;
        }
        TextMeshProUGUI Label(RectTransform rt,string value,float size,bool bold,Color color,TextAlignmentOptions align)
        {
            var t=rt.gameObject.AddComponent<TextMeshProUGUI>();
            var font=bold?catalog.bold:catalog.regular;
            if(font) t.font=font;
            t.fontSize=size; t.enableAutoSizing=true; t.fontSizeMax=size; t.fontSizeMin=10;
            t.color=color; t.alignment=align; t.raycastTarget=false; t.richText=false; t.text=value;
            return t;
        }
        static void Bind(Image image,UnityEngine.Events.UnityAction onClick)
        {
            image.raycastTarget=true;
            var btn=image.gameObject.AddComponent<Button>();
            btn.targetGraphic=image;
            var navigation=btn.navigation; navigation.mode=Navigation.Mode.None; btn.navigation=navigation;
            var c=btn.colors; c.highlightedColor=Color.white; c.pressedColor=new Color(.75f,.85f,.9f); btn.colors=c;
            btn.onClick.AddListener(onClick);
        }
        void Build()
        {
            var cv=GetComponent<Canvas>(); cv.renderMode=RenderMode.ScreenSpaceOverlay; cv.sortingOrder=150;
            var scaler=GetComponent<CanvasScaler>();
            scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1920,1080); scaler.matchWidthOrHeight=.5f;
            var mask=Paint(RectAt(transform,"Fondo",0,0,1920,1080),Color.black);
            mask.raycastTarget=true;
            stage=RectAt(transform,"Escena",0,0,1920,1080);
            round=Rounded();
            bg=Art("Fondo escena",0,0,1920,1080);
            veil=Paint(RectAt(stage,"Sombra fotos",0,0,1920,1080),new Color32(8,26,38,206));
            a=Art("Foto aula",48,180,896,504);
            b=Art("Foto río",976,180,896,504);
            projection=Art("Proyección",662,302,596,335);
            left=Art("Izquierda",0,130,768,950);
            right=Art("Derecha",1152,130,768,950);
            title=Label(RectAt(stage,"Cartela",230,200,1460,680),"",60,false,Color.white,TextAlignmentOptions.Center);
            var badge=RectAt(stage,"Lugar",32,32,840,80);
            Paint(badge,Panel,round);
            caption=Label(RectAt(badge,"Rótulo",48,0,1824,1080),"",28,true,Dim,TextAlignmentOptions.Center);
            var tap=Paint(RectAt(stage,"Avanzar",0,0,1920,1080),Color.clear);
            Bind(tap,Advance);
            dialog=RectAt(stage,"Diálogo",96,821,1728,227);
            Paint(dialog,Panel,round);
            speaker=Label(RectAt(dialog,"Nombre",40,40,1350,290),"",38,true,Accent,TextAlignmentOptions.Left);
            counter=Label(RectAt(dialog,"Contador",1530,40,350,290),"",26,true,Dim,TextAlignmentOptions.Right);
            Paint(RectAt(dialog,"Separador",40,352,1840,10),new Color32(255,255,255,28));
            text=Label(RectAt(dialog,"Texto",40,390,1490,615),"",38,false,Color.white,TextAlignmentOptions.Left);
            var next=RectAt(dialog,"Continuar",1570,506,310,365);
            Bind(Paint(next,Go,round),Advance);
            Label(RectAt(next,"Texto",80,0,1760,1080),"Continuar",30,true,new Color32(3,27,23,255),TextAlignmentOptions.Center);
            skip=RectAt(transform,"Saltar cinemática",1496,32,392,80);
            Fit();
            Bind(Paint(skip,Panel,round),Skip);
            Label(RectAt(skip,"Texto",60,0,1800,1080),"Saltar cinemática",30,true,Accent,TextAlignmentOptions.Center);
        }
        void Fit()
        {
            if (!stage || Screen.width==0 || Screen.height==0) return;
            Rect safe=lastSafeArea=Screen.safeArea;
            if(safe.width<=0 || safe.height<=0) safe=new Rect(0,0,Screen.width,Screen.height);
            float scale=Mathf.Min(safe.width/1920f,safe.height/1080f);
            var half=new Vector2(960,540)*scale;
            var norm=new Vector2(1f/Screen.width,1f/Screen.height);
            stage.anchorMin=Vector2.Scale(safe.center-half,norm);
            stage.anchorMax=Vector2.Scale(safe.center+half,norm);
            stage.offsetMin=stage.offsetMax=Vector2.zero;

            // Las ilustraciones conservan 16:9. El botón sigue el borde seguro en panorámica.
            if (!skip) return;
            skip.anchorMin=Vector2.Scale(safe.max-new Vector2(424,112)*scale,norm);
            skip.anchorMax=Vector2.Scale(safe.max-new Vector2(32,32)*scale,norm);
            skip.offsetMin=skip.offsetMax=Vector2.zero;
        }
        void OnRectTransformDimensionsChange(){Fit();}
        void Draw()
        {
            StopAllCoroutines(); typing=reveal=false;
            var p=steps[index];
            bool compare=p.fondo=="Comparar",project=p.fondo=="Proyectar";
            Set(bg,compare?"F03":project?"F04":p.fondo);
            veil.enabled=compare; Set(a,compare?"M02":null); Set(b,compare?"D02":null);
            Set(projection,project?"D02":null);
            Set(left,p.izq,p.voz!="Vale");
            Set(right,p.der,p.voz!=((p.der??"").StartsWith("P02")?"Nico":"Luz"));
            title.text=p.fondo=="Negro"?p.texto:"";
            caption.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(p.rotulo));
            caption.text=p.rotulo;
            dialog.gameObject.SetActive(false);
            if(string.IsNullOrEmpty(p.voz)) return;
            int n=0;for(int k=0;k<=index;k++)if(!string.IsNullOrEmpty(steps[k].voz)) n++;
            counter.text=n+" / "+total;
            speaker.text=p.voz;
            text.text=p.texto;
            reveal=p.fondo=="D03" && index>0 && steps[index-1].fondo=="Negro";
            if(reveal) StartCoroutine(PhotoPause()); else BeginLine();
        }
        IEnumerator PhotoPause(){yield return new WaitForSecondsRealtime(2);BeginLine();}
        void BeginLine()
        {
            reveal=false; dialog.gameObject.SetActive(true);
            text.maxVisibleCharacters=0;typing=true;StartCoroutine(TypeLine());
        }
        IEnumerator TypeLine()
        {
            float count=0;
            while(count<text.text.Length)
            {
                count+=Time.unscaledDeltaTime*44f;
                text.maxVisibleCharacters=Mathf.CeilToInt(count);
                yield return null;
            }
            typing=false;text.maxVisibleCharacters=int.MaxValue;
        }
        void Advance()
        {
            if(closing || Time.frameCount==startFrame || lastInput==Time.frameCount)return;
            lastInput=Time.frameCount;
            if(reveal) return;
            if(typing){StopAllCoroutines();typing=false;text.maxVisibleCharacters=int.MaxValue;return;}
            if(++index>=steps.Length) End(false); else Draw();
        }
        void Skip(){if(!closing && Time.frameCount!=startFrame)End(true);}
        void Update()
        {
            if(Screen.safeArea!=lastSafeArea) Fit();
            if(closing || Time.frameCount==startFrame)return;
#if ENABLE_INPUT_SYSTEM
            var kb=Keyboard.current;
            if(kb==null)return;
            if(kb.escapeKey.wasPressedThisFrame)Skip();
            else if(kb.spaceKey.wasPressedThisFrame || kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)Advance();
#elif ENABLE_LEGACY_INPUT_MANAGER
            if(Input.GetKeyDown(KeyCode.Escape))Skip();
            else if(Input.GetKeyDown(KeyCode.Space)||Input.GetKeyDown(KeyCode.Return))Advance();
#endif
        }
        void End(bool skipped)
        {
            if(closing)return;
            closing=true; StopAllCoroutines();StartCoroutine(Finish(skipped));
        }
        IEnumerator Finish(bool skipped)
        {
            yield return null;
            var callback=onClosed;onClosed=null;
            Close();
            callback?.Invoke(skipped);
        }

        void Close()
        {
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        void OnDisable()
        {
            if (active != this) return;
            input?.Restore();
            input = null;
            active = null;
        }

        Sprite Rounded()
        {
            texture=new Texture2D(64,64,TextureFormat.RGBA32,false);
            texture.wrapMode=TextureWrapMode.Clamp;
            for(int y=0;y<64;y++)for(int x=0;x<64;x++)
            {
                float dx=Mathf.Max(0,Mathf.Abs(x-31.5f)-12),dy=Mathf.Max(0,Mathf.Abs(y-31.5f)-12);
                texture.SetPixel(x,y,new Color(1,1,1,Mathf.Clamp01(20.5f-Mathf.Sqrt(dx*dx+dy*dy))));
            }
            texture.Apply(false,true);
            return Sprite.Create(texture,new Rect(0,0,64,64),Vector2.one*.5f,100,0,SpriteMeshType.FullRect,new Vector4(20,20,20,20));
        }
        void OnDestroy()
        {
            if(active==this)active=null;
            if(round)Destroy(round);
            if(texture)Destroy(texture);
        }
    }
}
