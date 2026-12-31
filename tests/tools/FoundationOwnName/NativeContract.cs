// 作用：直接检查本地游戏与插件程序集的成员、身份链和显示边界；不执行游戏。
using System;
using System.Linq;
using Mono.Cecil;

internal static class NativeContract
{
    internal static void Verify(string gameFile, string modFile)
    {
        using var game = AssemblyDefinition.ReadAssembly(gameFile);
        using var mod = AssemblyDefinition.ReadAssembly(modFile);
        var types = game.MainModule.Types;
        TypeDefinition Native(string name) => types.Single(t => t.FullName == name);
        MethodDefinition Get(TypeDefinition t, string name, params string[] parameters) =>
            t.Methods.Single(m => m.Name == name && m.Parameters.Select(p => p.ParameterType.Name).SequenceEqual(parameters));
        string[] Calls(MethodDefinition m) => m.Body.Instructions.Where(i => i.Operand is MethodReference)
            .Select(i => ((MethodReference)i.Operand).Name).ToArray();
        int n = 0;
        void Check(bool ok, string what) { if (!ok) throw new Exception(what); n++; }
        void All(MethodDefinition m, params string[] names)
        {
            var calls = Calls(m); foreach (var name in names) Check(calls.Contains(name), m.Name + ": " + name);
        }
        All(Get(Native("PlayerManager"),"Spawn","S_ENTER_GAME"), "set_MyPlayer", "ChangeMyPlayer", "SetInfo");
        Check(!Calls(Get(Native("PlayerManager"),"Spawn","S_ADD_PLAYER")).Contains("set_MyPlayer"), "普通远端角色不是 MyPlayer");
        All(Get(Native("PlayerManager"),"ChangeMyPlayer","Int32"), "set_TargetPlayer","get_MyPlayer","get_PlayerId","SetActive");
        All(Get(Native("NetworkManager"), "SendEnterPacket"),"GetUserID","set_PlayerId");
        All(Get(Native("MyPlayer"),"SetInfo","S_ENTER_GAME"),"get_AccountId","set_AccountID","get_DisplayName","SetInfo");
        All(Get(Native("GameManagerEX"),"Dead"), "HidePlayer","get_NameTag","SetActive");
        All(Get(Native("Player"),"ToggleEffects","Boolean"),"get_NameTag","get_Emotion","SetActive");
        All(Get(Native("MyPlayer"),"HidePlayer","Boolean"),"get_Collider","set_isTrigger");
        All(Get(Native("UIManager"),"get_IsCutscene"),"get_IsStagingTransition","get_IsPlaying");
        var feature = mod.MainModule.Types.Where(t => t.Namespace == "DT_Tools.Foundation.Features.ShowTrueName").ToArray();
        var view = feature.Single(t => t.Name == "GameView");
        All(view.Methods.Single(m => m.Name=="Create"),"get_MyPlayer","get_TargetPlayer","GetUserID","GetSteamID64","IsLoggedIn","get_AccountID","Owns","get_NameText");
        All(view.Methods.Single(m => m.Name=="Ordinary"),"get_IsNameTagForceHidden","get_IsExecutedHidden","get_IsPresenceSilhouette","get_HideIdentity","get_Emotion","get_activeInHierarchy","get_Collider","get_isTrigger","get_IsCutscene","get_IsPlayingBlockingCutscene","get_CanControl","get_CameraTarget","get_Target","get_IsFixed","Visible");
        All(view.Methods.Single(m => m.Name=="Session"),"get_IsAlive","get_IsSpectator","get_IsPlaying","get_IsSoloLab","Eligible");
        All(view.Methods.Single(m => m.Name=="LateUpdate"),"get_TargetPlayer","Ordinary","get_activeSelf","get_text","set_text");
        var calls = feature.SelectMany(t=>t.Methods).Where(m=>m.HasBody).SelectMany(Calls).ToArray();
        Check(!calls.Any(name => new[]{"get_Players","get_PrivateInfo","get_KnownBlackIds","SetNameColor","ToggleEffects","Send","SendPacket","set_IsAlive"}.Contains(name)), "不遍历玩家、不读私有信息、不发包、不改角色");
        var died = feature.Single(t=>t.Name=="Patch").Methods.Single(m=>m.Name=="Died");
        Check(Calls(died).SequenceEqual(new[]{"Clear"}), "死亡只清理");
        Console.WriteLine($"本人名牌：本地游戏和已编译插件 {n} 项签名/IL 契约通过。");
    }
}
