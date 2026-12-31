// 头像注册表：自动扫描 avatars/ 目录，原图即用，无需跑脚本、无需改代码。
// 推荐直接丢官方原图 pin_statement_<角色>.png（136×136 带描边）进来，运行时 canvas 自动
// 剥描边 + 圆形遮罩；任意其他 png（SD 裁剪等）也会自动套圆形遮罩。官方 _0/_1 切片变体
// 天然跳过，皮肤款 pin_statement_<角色>_Costume1.png 自动识别。
// 查找顺序：精确名 → 剥离 _Costume1 的基础款 → Someone 剪影兜底。
// 个人色不在这里维护：C# 桥接层（WebTabletAvatar.ColorOf）随消息 payload 直接下发。
import { reactive } from 'vue';

const modules = import.meta.glob('./avatars/*.png', { eager: true, import: 'default' });

const RAW = {};
for (const [path, url] of Object.entries(modules)) {
  let name = path.slice(path.lastIndexOf('/') + 1).replace(/\.png$/, '');
  if (name.startsWith('pin_statement_')) name = name.slice('pin_statement_'.length);
  if (/_\d+$/.test(name)) continue; // 官方 _0/_1 切片变体跳过
  RAW[name] = url;
}

// 运行时加工结果（name → dataURL）；加工完成前先显示原图，完成后响应式刷新。
const PROCESS = reactive({});

const PIN_BORDER = 10; // 官方 pin_statement 外圈描边厚度（136×136 统一模板）
const OUT = 128;

function loadImage(url) {
  return new Promise((resolve, reject) => {
    const img = new Image();
    img.onload = () => resolve(img);
    img.onerror = reject;
    img.src = url;
  });
}

async function process(url, name) {
  try {
    const img = await loadImage(url);
    const w = img.naturalWidth;
    const h = img.naturalHeight;
    const cv = document.createElement('canvas');
    cv.width = w;
    cv.height = h;
    const ctx = cv.getContext('2d');
    ctx.drawImage(img, 0, 0);

    // 官方 pin 模板判定：四角透明 + 四边中点是同一种饱和描边色 → 内缩剥边。
    // 注意描边颜色不固定：大多数角色是签名粉 #FE2E70，Shulan 是绿 #55FE2E，
    // 所以只要求"四边同色且饱和"，不限定具体色相；厚度沿中线逐边实测（约 10px）。
    let inset = 0;
    try {
      const data = ctx.getImageData(0, 0, w, h).data;
      const at = (x, y) => {
        const i = (y * w + x) * 4;
        return [data[i], data[i + 1], data[i + 2], data[i + 3]];
      };
      const saturated = (c) => c[3] > 128 && Math.max(c[0], c[1], c[2]) - Math.min(c[0], c[1], c[2]) > 60;
      const sameHue = (a, b) =>
        Math.abs(a[0] - b[0]) <= 28 && Math.abs(a[1] - b[1]) <= 28 && Math.abs(a[2] - b[2]) <= 28;
      const corner = [at(1, 1), at(w - 2, 1), at(1, h - 2), at(w - 2, h - 2)];
      const mid = [at(2, h >> 1), at(w - 3, h >> 1), at(w >> 1, 2), at(w >> 1, h - 3)];
      if (corner.every((c) => c[3] < 50) && mid.every(saturated) && mid.every((c) => sameHue(c, mid[0]))) {
        const dirs = [
          [1, 0, 2, h >> 1],
          [-1, 0, w - 3, h >> 1],
          [0, 1, w >> 1, 2],
          [0, -1, w >> 1, h - 3],
        ];
        let t = PIN_BORDER;
        for (const [dx, dy, x0, y0] of dirs) {
          let i = 0;
          while (i < w / 2 - 2 && i < h / 2 - 2 && saturated(at(x0 + dx * i, y0 + dy * i)) && sameHue(at(x0 + dx * i, y0 + dy * i), mid[0])) i++;
          t = Math.max(t, i + 1);
        }
        inset = Math.min(t, Math.round((w * 14) / 136));
      }
    } catch {
      /* 画布读取失败（跨域等）则不做剥边 */
    }

    const out = document.createElement('canvas');
    out.width = OUT;
    out.height = OUT;
    const octx = out.getContext('2d');
    octx.drawImage(cv, inset, inset, w - inset * 2, h - inset * 2, 0, 0, OUT, OUT);
    // 圆形遮罩
    octx.globalCompositeOperation = 'destination-in';
    octx.beginPath();
    octx.arc(OUT / 2, OUT / 2, OUT / 2, 0, Math.PI * 2);
    octx.fillStyle = '#fff';
    octx.fill();
    PROCESS[name] = out.toDataURL('image/png');
  } catch {
    /* 加载失败则保持原图 */
  }
}

for (const [name, url] of Object.entries(RAW)) process(url, name);

export function avatarSrc(key) {
  if (!key) return PROCESS.Someone || RAW.Someone;
  return (
    PROCESS[key] ||
    RAW[key] ||
    PROCESS[key.replace(/_Costume\d+$/, '')] ||
    RAW[key.replace(/_Costume\d+$/, '')] ||
    PROCESS.Someone ||
    RAW.Someone
  );
}
