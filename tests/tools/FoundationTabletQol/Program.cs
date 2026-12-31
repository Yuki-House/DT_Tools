// 作用：验证确认、取消、选项变化及关闭后的回调；不执行真实提交。
using System;
using DT_Tools.Foundation.Features.TabletQol;

var gate = new Confirmation(); var a = new object(); var b = new object(); var clue = new object(); var other = new object();
int commits = 0, runs = 0;
void Must(bool ok, string msg) { if (!ok) throw new Exception(msg); }
long Open() => gate.Open(a, clue);
void Click() { ++runs; if (gate.TakeNativePass(a, clue)) ++commits; }
long first = Open(); Must(!gate.TakeNativePass(a, clue), "未确认不能调用");
Must(gate.Confirm(first, a, clue, true, Click) && commits == 1 && runs == 1, "确认仅原生一次");
Must(!gate.Confirm(first, a, clue, true, Click) && !gate.TakeNativePass(a, clue), "重复点击无效");
foreach (Action cancel in new Action[] { gate.Cancel, () => gate.Open(b, other) })
{
    var old = Open(); cancel(); Must(!gate.Confirm(old, a, clue, true, Click), "旧回调无效");
}
Must(!gate.Confirm(Open(), a, other, true, Click), "选中对象变更");
Must(!gate.Confirm(Open(), b, clue, true, Click), "窗口变更");
Must(!gate.Confirm(Open(), a, clue, false, Click), "重新校验未通过");
var stale = Open(); var fresh = Open(); Must(!gate.Confirm(stale, a, clue, true, Click) && gate.IsOpen(fresh), "过期确认不能取消当前确认");
Must(gate.Confirm(fresh, a, clue, true, () => { Must(!gate.Confirm(fresh, a, clue, true, Click), "重复入栈"); Must(!gate.TakeNativePass(a, other), "不能串线索"); Click(); Click(); }), "有效范围");
Must(commits == 2 && runs == 3, "同一许可只能用一次");
try { gate.Confirm(Open(), a, clue, true, () => throw new ApplicationException()); throw new Exception("未传播故障"); } catch (ApplicationException) { }
Must(!gate.TakeNativePass(a, clue), "失败后无残留");
gate.Confirm(Open(), a, clue, true, () => { }); Must(!gate.TakeNativePass(a, clue), "原生拒绝后无残留");
Console.WriteLine("平板线索确认：通过（首次拦截、同窗同选项、一次性、取消、关闭与原生拒绝）");

var guarded = new Confirmation();
bool clueTab = true, eligible = true;
int checkedByGame = 0, photos = 0, clues = 0;
object popup = new object(), focus = new object();
long ticket = 0;
void NativeClick()
{
    checkedByGame++;
    if (!eligible) return;
    if (!clueTab) { photos++; return; }
    if (guarded.TakeNativePass(popup, focus)) { clues++; return; }
    ticket = guarded.Open(popup, focus);
}
void UserConfirm() => guarded.Confirm(ticket, popup, focus, clueTab && eligible, NativeClick);
NativeClick();
Must(checkedByGame == 1 && clues == 0, "首次点击无提交");
UserConfirm(); UserConfirm();
Must(checkedByGame == 2 && clues == 1, "原生重验，一次提交");
NativeClick(); guarded.Cancel(); UserConfirm();
Must(clues == 1, "关闭后无法提交");
NativeClick(); focus = new object(); UserConfirm();
Must(clues == 1, "选项已替换");
NativeClick(); clueTab = false; UserConfirm();
Must(photos == 0 && clues == 1, "切换照片标签不会由确认按钮提交照片");
NativeClick(); Must(photos == 1 && clues == 1, "原生照片不受拦截");
clueTab = true; NativeClick(); eligible = false; UserConfirm();
Must(clues == 1, "确认前阶段或额度变化不再提交");
Console.WriteLine("平板原生交互契约：通过（原生重验、照片隔离、选中项、阶段与窗口变化）");

var nested = Open();
long next = 0;
gate.Confirm(nested, a, clue, true, () => next = gate.Open(b, other));
Must(gate.IsOpen(next), "迟到回调不清除新窗口");

ScrollbarTests.Run();
DispatchTests.Run();
