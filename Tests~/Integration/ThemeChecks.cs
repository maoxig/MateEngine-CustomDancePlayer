using System;
using System.Collections;
using System.IO;
using System.Linq;
using CustomDancePlayer;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.UI;

public partial class DanceAudit
{
    private IEnumerator ThemeChecks()
    {
        if (!Environment.GetCommandLineArgs().Contains("--cdp-isolated-output") ||
            !Path.GetFileName(Application.persistentDataPath).StartsWith("MEAudit",StringComparison.Ordinal))
            throw new InvalidOperationException("Use an isolated copy.");
        output=Path.Combine(OutputDirectory(),"theme");
        Directory.CreateDirectory(output);
        while(DanceBootstrap.Root==null) yield return null;
        ui=DanceBootstrap.Root.GetComponentInChildren<DancePlayerUIManager>(true);
        yield return new WaitForSecondsRealtime(3);
        yield return WaitForLibrary();
        ui.SetPanelVisible(false);
        var menus=UnityEngine.Object.FindFirstObjectByType<MenuActions>();
        var official=menus.menuEntries.First(m=>m.menu && m.menu.name.IndexOf("setting",StringComparison.OrdinalIgnoreCase)>=0).menu;
        official.SetActive(true);
        yield return new WaitForSecondsRealtime(.6f);
        yield return Capture("host");
        var shell=official.GetComponentsInChildren<Image>(true).First(i=>i.name=="OuterMenu");
        official.SetActive(false);
        ui.SetPanelVisible(true);
        DanceSettingsHandler.Instance.data.enableDanceUIFollow=false;
        ui.Window.SetMiniMode(false);
        DanceLocale.Set("zh-CN");
        foreach(string page in new[]{"library","settings","import"})
        {
            ui.Window.SetTab(page);
            var follow=DanceSettingsHandler.Instance.hipsFollower;
            follow.enabled=false;
            follow.GetComponent<RectTransform>().anchoredPosition=new Vector2(-342,0);
            yield return new WaitForSecondsRealtime(.5f);
            yield return Capture(page);
            Record("visible-"+page,ui.Window.isActiveAndEnabled && ui.Window.GetComponentsInChildren<Button>().Length>4);
        }
        ui.Window.SetTab("library");
        var theme=ThemeManager.Instance;
        var panel=ui.Window.GetComponentsInChildren<Image>().First(i=>i.name=="PlayerPanel");
        var fill=ui.Window.GetComponentsInChildren<Image>().First(i=>i.name=="Fill");
        var field=ui.Window.GetComponentInChildren<InputField>();
        var backdrop=panel.transform.Find("Backdrop");
        var effects=backdrop.GetComponentsInChildren<Graphic>();
        var moving=effects.First(e=>e is RawImage || e.GetType().Name=="MenuHeartParticles");
        var heart=official.GetComponentsInChildren<Graphic>(true).FirstOrDefault(e=>e.GetType().Name=="MenuHeartParticles");
        Record("background",backdrop.GetSiblingIndex()==0 && effects.All(e=>!e.raycastTarget) && moving.isActiveAndEnabled &&
            (heart ? moving!=heart && moving.material==heart.material && moving.mainTexture==heart.mainTexture :
              moving.mainTexture.name=="PTex_Shelf_ForeGround"), new{moving.name,texture=moving.mainTexture.name,effects=effects.Length});
        ui.SetPanelVisible(false);
        Record("background-hidden",!moving.isActiveAndEnabled);
        ui.SetPanelVisible(true);
        yield return new WaitForSecondsRealtime(1);
        yield return Capture("motion");
        var start=panel.material.color;
        var slider=fill.material.color;
        var card=ui.Window.GetComponentsInChildren<Image>().First(i=>i.transform.parent && i.transform.parent.name=="Content");
        var normal=card.material.color;
        Record("native-frame",panel.sprite==shell.sprite && panel.material==shell.material,new{shell.material.name,fill=fill.material.name});
        var hue=theme.hue;
        var saturation=theme.saturation;
        theme.SetHue(hue+.36f);
        theme.SetSaturation(1.25f);
        yield return new WaitForSecondsRealtime(.65f);
        yield return Capture("shift");
        Record("row-recolored",card.material.color!=normal,new{card.material.name,normal=normal.ToString(),changed=card.material.color.ToString()});
        Record("live-color",panel.material.color!=start && panel.material==shell.material && fill.material.color!=slider &&
            ui.Window.GetComponentInChildren<InputField>()==field,new{start=start.ToString(),after=panel.material.color.ToString(),
                 slider=slider.ToString(),shifted=fill.material.color.ToString()});
        ui.Window.SetTab("import");
        yield return new WaitForSecondsRealtime(.3f);
        var draft=ui.Window.GetComponentInChildren<InputField>();
        var draftColor=draft.GetComponent<Image>().material.color;
        theme.SetSaturation(0f);
        yield return new WaitForSecondsRealtime(.3f);
        Record("composer-live",draft.GetComponent<Image>().material.color!=draftColor && ui.Window.GetComponentInChildren<InputField>()==draft);
        theme.SetSaturation(1.25f);
        ui.Window.SetTab("library");
        DanceLocale.Set("en");
        ui.Window.SetTab("library");
        yield return new WaitForSecondsRealtime(.5f);
        yield return Capture("english");
        ui.Window.SetMiniMode(true);
        yield return new WaitForSecondsRealtime(.5f);
        yield return Capture("mini");
        var compact=ui.Window.GetComponentsInChildren<Image>().First(i=>i.name=="PlayerPanel");
        if (heart)
        {
            var nativeCount=heart.GetType().GetField("count");
            var small=compact.GetComponentsInChildren<Graphic>().First(e=>e.GetType()==heart.GetType());
            Record("mini-density",(int)nativeCount.GetValue(small)<=12 && (int)nativeCount.GetValue(heart)>12,
                new{source=nativeCount.GetValue(heart),mini=nativeCount.GetValue(small)});
        }
        Record("mini-background",compact.transform.Find("Backdrop").GetComponentsInChildren<Graphic>().Length==effects.Length && !moving);
        Record("mini-theme",compact.material==shell.material && compact.material.color!=start);
        theme.SetHue(hue);
        theme.SetSaturation(saturation);
        yield return new WaitForSecondsRealtime(.65f);
        yield return Capture("restored");
        Record("restored",compact.material.color==start);
        Record("mini",ui.Window.IsMini && ui.Window.GetComponentsInChildren<Button>().Length>=5);
        File.WriteAllText(Path.Combine(output,"results.json"),JsonConvert.SerializeObject(results,Formatting.Indented));
        Logger.LogInfo("THEME_COMPLETE");
    }
}
