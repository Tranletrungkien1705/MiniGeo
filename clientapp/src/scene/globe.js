// Vietnam as a sunlit relief table: real longitude/latitude, hand-drawn coast line (a picture, not a survey map), Hoang Sa and Truong Sa included.
// One pin per province: taller pin = more dealers and gates there. Everything is generated here.
import {
  BufferAttribute, BufferGeometry, CatmullRomCurve3, Color, ConeGeometry, CylinderGeometry, DataTexture, Group, InstancedMesh, LinearFilter, LinearMipmapLinearFilter, Matrix4, Mesh, MeshBasicMaterial, MeshStandardMaterial, PlaneGeometry,
  RedFormat, RepeatWrapping, RingGeometry, ShaderMaterial, SphereGeometry, Sprite, SpriteMaterial, TorusGeometry, TubeGeometry, Vector2, Vector3,
} from 'three';
import { mergeGeometries } from 'three/examples/jsm/utils/BufferGeometryUtils.js';
import { clamp, noise, normalsOf, paint, pixels, rnd, tint } from './stage.js';

const VN = [[102.2, 22.4], [102.8, 22.6], [103.5, 22.7], [104.0, 22.5], [104.8, 22.9], [105.3, 23.35], [105.9, 22.95], [106.7, 22.85], [106.6, 22.3], [107.3, 21.95], [108.05, 21.5], [107.4, 21.1], [106.9, 20.8], [106.6, 20.3], [106.0, 19.95], [105.8, 19.3], [105.65, 18.8], [106.1, 18.25], [106.5, 17.85], [106.75, 17.3], [107.3, 16.85], [108.0, 16.35], [108.35, 16.05], [108.75, 15.4], [109.05, 14.6], [109.3, 13.8], [109.35, 12.9], [109.3, 12.1], [109.0, 11.5], [108.3, 11.05], [107.6, 10.6], [107.0, 10.35], [106.75, 9.9], [106.5, 9.5], [105.9, 9.2], [105.3, 8.8], [104.75, 8.6], [104.85, 9.4], [105.05, 9.95], [104.5, 10.4], [105.1, 10.95], [105.8, 11.0], [106.2, 10.95], [105.85, 11.6], [106.5, 11.7], [107.0, 12.0], [107.55, 12.35], [107.55, 13.3], [107.35, 14.1], [107.6, 14.8], [107.55, 15.4], [107.0, 16.0], [106.6, 16.6], [106.2, 17.1], [105.7, 17.6], [105.2, 18.2], [104.5, 18.65], [103.95, 19.25], [104.6, 19.6], [104.7, 20.2], [104.0, 20.45], [103.5, 20.8], [103.1, 20.9], [102.8, 21.4], [102.65, 21.75]];
const REST = [[104.5, 10.4], [104.0, 10.55], [103.5, 10.6], [103.0, 11.4], [102.3, 12.2], [101.6, 12.7], [100.9, 12.8], [100.95, 13.45], [100.1, 13.4], [99.9, 12], [96, 11], [96, 28], [118, 28], [118, 23.4], [114, 22.4], [112, 21.8], [110.9, 21.3], [110.5, 20.4], [109.95, 20.35], [109.8, 21.4], [109.1, 21.5], [108.05, 21.5], [107.3, 21.95], [105.4, 21.6], [104.9, 20], [105.3, 18.6], [106.2, 17.35], [107.3, 16.2], [108, 15.3], [107.9, 14], [107.9, 12.6], [107.2, 11.8], [106.5, 11.2], [105.9, 10.8], [105.1, 10.6]];
const HAINAN = [[108.68, 19.25], [109.05, 19.7], [109.25, 19.92], [109.65, 20.0], [110.1, 20.08], [110.55, 20.08], [111.02, 19.95], [110.95, 19.62], [110.6, 19.3], [110.5, 18.8], [110.08, 18.42], [109.7, 18.2], [109.15, 18.32], [108.7, 18.5], [108.62, 18.9]];
const ISLES = [[103.98, 10.22, 0.2], [106.6, 8.7, 0.09], [107.15, 20.78, 0.14], [108.2, 9.95, 0.06], // Phu Quoc, Con Dao, Cat Ba, Phu Quy
[111.62, 16.5, 0.1], [111.78, 16.45, 0.07], [111.5, 16.35, 0.06], [112.33, 16.83, 0.11], [112.35, 16.97, 0.06], [112.73, 16.66, 0.07], [111.2, 15.78, 0.07], [112.55, 16.35, 0.06], // Hoang Sa: Luoi Liem group, An Vinh group, Linh Con, Tri Ton
  [111.92, 8.65, 0.11], [112.9, 7.9, 0.08], [113.83, 8.85, 0.08], [114.33, 9.89, 0.09], [114.37, 10.18, 0.09], [114.48, 10.38, 0.07], [114.33, 11.43, 0.1], [113.85, 10.75, 0.07], [112.9, 9.4, 0.07], [112.35, 9.65, 0.06], [115.0, 9.75, 0.06]]; // Truong Sa
const HILLS = [[103.8, 22.3, 0.85, 1.5], [103.2, 21.6, 0.9, 1.1], [105.0, 22.7, 0.9, 1.0], [106.3, 22.4, 0.7, 0.7], [104.4, 19.6, 0.8, 1.1], [105.2, 18.4, 0.55, 0.9], [106.2, 17.4, 0.5, 0.85], [107.0, 16.4, 0.5, 0.95], [107.7, 15.3, 0.7, 1.35], [108.0, 14.3, 0.9, 0.95], [108.2, 12.9, 0.9, 0.85], [108.5, 12.0, 0.65, 1.15], [107.8, 11.7, 0.6, 0.7], [102, 19.5, 1.8, 1.0], [103.6, 17.8, 0.8, 0.5], [101, 22, 1.6, 1.2], [108, 23.6, 1.6, 0.7], [112, 23.6, 1.8, 0.7], [109.45, 18.85, 0.24, 0.42], [109.85, 18.72, 0.2, 0.34], [109.15, 18.95, 0.18, 0.26], [103.4, 11.9, 0.7, 0.7]];
const RIVERS = [[[103.9, 22.55], [104.6, 21.8], [105.3, 21.25], [105.85, 21.05], [106.2, 20.6], [106.6, 20.25]], [[103.2, 21.8], [104.1, 21.2], [105.3, 20.9], [105.4, 21.25]], [[104.9, 11.6], [105.15, 10.85], [105.6, 10.4], [106.1, 10.2], [106.6, 9.9]], [[105.05, 11.1], [105.35, 10.5], [105.8, 10.05], [106.3, 9.6]], [[107.3, 11.6], [106.9, 11.05], [106.75, 10.6]], [[104.3, 19.4], [105.0, 18.9], [105.7, 18.75]], [[107.9, 14.6], [108.6, 13.9], [109.1, 13.1]], [[105.9, 13.9], [105.95, 12.7], [105.1, 11.9], [104.9, 11.6]]];
const ROAD = [[106.75, 21.85], [106.2, 21.25], [105.85, 21.0], [105.95, 20.2], [105.75, 19.8], [105.65, 18.75], [105.95, 18.3], [106.55, 17.55], [107.1, 16.8], [107.6, 16.4], [108.15, 16.02], [108.75, 15.15], [109.1, 14.1], [109.2, 13.1], [109.1, 12.25], [108.75, 11.55], [108.1, 11.0], [107.2, 10.95], [106.7, 10.8], [106.1, 10.3], [105.75, 10.05], [105.3, 9.5], [105.15, 9.15]];
const SX = 1.04; const LNG = 107.6; const LAT = 15.4; const W = 24; const D = 20; // table size in world units
const X = (lng) => (lng - LNG) * SX; const Z = (lat) => (LAT - lat);
const seg = (px, py, [ax, ay], [bx, by]) => { const dx = bx - ax; const dy = by - ay; const t = clamp(((px - ax) * dx + (py - ay) * dy) / (dx * dx + dy * dy || 1), 0, 1); return Math.hypot(px - ax - dx * t, py - ay - dy * t); };
function sdf(poly, x, y) { let d = 1e9; let ins = false; for (let i = 0, j = poly.length - 1; i < poly.length; j = i++) { const a = poly[i]; const b = poly[j]; d = Math.min(d, seg(x, y, a, b)); if ((a[1] > y) !== (b[1] > y) && x < ((b[0] - a[0]) * (y - a[1])) / (b[1] - a[1]) + a[0]) ins = !ins; } return ins ? d : -d; }
const path = (pts, x, y) => { let d = 1e9; for (let i = 1; i < pts.length; i++) d = Math.min(d, seg(x, y, pts[i - 1], pts[i])); return d; };

export function build({ scene, camera, gl, key, redraw }) {
  scene.children.filter((o) => o.material?.type === 'ShadowMaterial').forEach((o) => { o.visible = false; });
  scene.environmentIntensity = 0.3; key.color.set('#ffd9a0'); key.intensity = 4.2; key.position.set(-11, 8.5, 3); key.shadow.mapSize.set(2048, 2048); key.shadow.normalBias = 0.05; key.shadow.radius = 3; Object.assign(key.shadow.camera, { left: -14, right: 14, top: 12, bottom: -12, near: 1, far: 40 });
  scene.children.filter((o) => o.isHemisphereLight).forEach((o) => { o.color.set('#bfe3ff'); o.groundColor.set('#5c5a32'); o.intensity = 0.75; });
  const time = { value: 0 };

  // coarse distance fields first, then heights and colours sampled from them
  const G = 200; const dv = new Float32Array(G * G); const dl = new Float32Array(G * G); const dr = new Float32Array(G * G);
  const lng = (u) => LNG + ((u - 0.5) * W) / SX; const lat = (v) => LAT - (v - 0.5) * D;
  for (let j = 0; j < G; j++) for (let i = 0; i < G; i++) { const x = lng(i / (G - 1)); const y = lat(j / (G - 1)); const k = j * G + i; let isl = -1e9; for (const [a, b, r] of ISLES) isl = Math.max(isl, r - Math.hypot(x - a, y - b)); dv[k] = Math.max(sdf(VN, x, y), isl); dl[k] = Math.max(dv[k], sdf(REST, x, y), sdf(HAINAN, x, y)); let r = 9; for (const q of RIVERS) r = Math.min(r, path(q, x, y)); dr[k] = r; }
  const smp = (f, u, v) => { const x = clamp(u, 0, 1) * (G - 1.001); const y = clamp(v, 0, 1) * (G - 1.001); const i = x | 0; const j = y | 0; const a = x - i; const b = y - j; const k = j * G + i; return (f[k] * (1 - a) + f[k + 1] * a) * (1 - b) + (f[k + G] * (1 - a) + f[k + G + 1] * a) * b; };
  const N = 512; const big = noise(N, 10, 6); const fine = noise(N, 48, 4); const nz = (f, u, v) => f[(((v * N) | 0) & 511) * N + (((u * N) | 0) & 511)];
  const height = (u, v) => {
    const x = lng(u); const y = lat(v); const n = nz(big, u, v); const f = nz(fine, u, v); const land = smp(dl, u, v) + (f - 0.5) * 0.07; if (land < 0) return Math.max(-0.35, land * 1.4);
    let h = 0; for (const [a, b, r, p] of HILLS) { const q = ((x - a) ** 2 + (y - b) ** 2) / (r * r); if (q < 6) h += p * Math.exp(-q * 1.15); }
    const ridge = 1 - Math.abs(n * 2 - 1); const shore = clamp(land * 2.2, 0, 1); const hill = Math.min(1.5, h) * shore;
    let r = 0.05 + shore * 0.035 + hill * (0.18 + Math.pow(ridge, 2.4) * 0.95) + (f - 0.5) * hill * 0.5 + f * 0.02; const rv = smp(dr, u, v); if (rv < 0.12) r = Math.min(r, 0.045 + rv * 1.2 + hill * 0.18); return r;
  };
  const C = 1024; const hs = new Float32Array(C * C); for (let j = 0; j < C; j++) for (let i = 0; i < C; i++) hs[j * C + i] = height(i / C, j / C);
  const mix = (a, b, t) => a.map((q, i) => q + (b[i] - q) * clamp(t, 0, 1));
  const map = pixels(C, (k, i, j) => {
    const u = i / C; const v = j / C; const h = hs[k]; const vn = smp(dv, u, v); const f = nz(fine, u, v); const g = nz(big, (u * 3.1) % 1, (v * 3.1) % 1); if (h < 0) return [196, 178, 128];
    const patch = nz(big, ((Math.floor(u * 190) * 37) % 512) / 512, ((Math.floor(v * 160 + Math.floor(u * 190) * 0.5) * 91) % 512) / 512); // paddy fields
    let c = vn < 0 ? mix([150, 140, 92], [196, 178, 122], (nz(big, u, v) - 0.3) * 2) : mix([88, 118, 44], [196, 172, 66], (patch - 0.35) * 2.6); c = mix(c, [36, 78, 34], h * 3.4 - 0.25); c = mix(c, [98, 92, 50], h * 1.7 - 0.75); c = mix(c, [160, 148, 120], h * 1.9 - 1.5); c = c.map((q) => q * (0.66 + f * 0.5 + (g - 0.5) * 0.35));
    const step = Math.abs(((h * 16) % 1) - 0.5) * 2; if (h > 0.16 && step > 0.88) c = c.map((q) => q * 1.28 + 10); // terraces
    if (vn < 0) { const m = c[0] * 0.3 + c[1] * 0.5 + c[2] * 0.2; c = mix(c, [m, m * 0.95, m * 0.82], 0.6).map((q) => q * (0.62 + patch * 0.42)); } else if (vn < 0.035 && smp(dl, u, v) > 0.09) c = [246, 226, 170]; // border line
    const rv = smp(dr, u, v); if (rv < 0.032 && h < 0.5) c = vn > 0 ? [62, 138, 150] : [58, 92, 96]; const sh = smp(dl, u, v); if (sh < 0.05) c = mix(c, [226, 206, 152], 1 - sh * 16); return c;
  });
  const nmap = normalsOf(Float32Array.from(hs, (h, k) => Math.max(h, -0.03) + nz(fine, ((k % C) / C * 2) % 1, (((k / C) | 0) / C * 2) % 1) * 0.045), C, 22);
  const geo = new PlaneGeometry(W, D, 300, 250).rotateX(-Math.PI / 2); { const p = geo.attributes.position; const uv = geo.attributes.uv; for (let i = 0; i < p.count; i++) { const u = uv.getX(i); const v = 1 - uv.getY(i); p.setY(i, hs[Math.min(C - 1, (v * C) | 0) * C + Math.min(C - 1, (u * C) | 0)]); } geo.computeVertexNormals(); }
  const CLOUD = 'uniform sampler2D cl; uniform float t; float cloud(vec2 p){ return smoothstep(.50,.72,.6*texture2D(cl,p*.045+vec2(t*.0032,t*.001)).r+.4*texture2D(cl,p*.11+vec2(t*.005,-t*.001)).r); }';
  const cl = new DataTexture(Uint8Array.from(big, (v) => clamp((v - 0.2) * 1.7, 0, 1) * 255), N, N, RedFormat); cl.wrapS = cl.wrapT = RepeatWrapping; cl.magFilter = LinearFilter; cl.minFilter = LinearMipmapLinearFilter; cl.generateMipmaps = true; cl.needsUpdate = true; const uCl = { value: cl };
  const land = new MeshStandardMaterial({ map, normalMap: nmap, roughness: 0.92, metalness: 0, transparent: true });
  land.onBeforeCompile = (s) => { s.uniforms.cl = uCl; s.uniforms.t = time; s.vertexShader = s.vertexShader.replace('#include <common>', '#include <common>\nvarying vec3 vW;').replace('#include <begin_vertex>', '#include <begin_vertex>\nvW=(modelMatrix*vec4(position,1.)).xyz;'); s.fragmentShader = s.fragmentShader.replace('#include <common>', `#include <common>\nvarying vec3 vW; ${CLOUD}`).replace('#include <map_fragment>', '#include <map_fragment>\ndiffuseColor.rgb*=1.-.5*cloud(vW.xz+vec2(-1.6,.5)); { vec2 q=abs(vW.xz)/vec2(12.,10.); diffuseColor.a*=smoothstep(1.,.8,max(q.x,q.y)+.12*texture2D(cl,vW.xz*.08).r); }'); };
  const relief = new Mesh(geo, land); relief.castShadow = relief.receiveShadow = true; scene.add(relief);

  // sea: colour from the distance to the shore, moving ripples, foam rings
  const depth = new DataTexture(Uint8Array.from(dl, (d) => clamp(-d / 2.4, 0, 1) * 255), G, G, RedFormat); depth.magFilter = depth.minFilter = LinearFilter; depth.needsUpdate = true;
  const sea = new Mesh(new PlaneGeometry(90, 70).rotateX(-Math.PI / 2), new ShaderMaterial({
    uniforms: { t: time, cl: uCl, dp: { value: depth }, sun: { value: new Vector3(-11, 8.5, 3).normalize() } },
    vertexShader: 'varying vec3 w; void main(){ w=(modelMatrix*vec4(position,1.)).xyz; gl_Position=projectionMatrix*viewMatrix*vec4(w,1.); }',
    fragmentShader: `varying vec3 w; uniform sampler2D dp; uniform vec3 sun; ${CLOUD}
      float rip(vec2 p){ return .5*texture2D(cl,p*.42+vec2(t*.013,-t*.009)).r+.35*texture2D(cl,p*1.1-vec2(t*.021,t*.012)).r+.25*texture2D(cl,p*2.7+vec2(t*.03,t*.02)).r; }
      void main(){ vec2 uv=w.xz/vec2(${W}.,${D}.)+.5; float inside=step(0.,uv.x)*step(uv.x,1.)*step(0.,uv.y)*step(uv.y,1.); float d=mix(1.,texture2D(dp,clamp(uv,0.,1.)).r,inside); d=max(d,smoothstep(.62,.95,max(abs(w.x)/12.,abs(w.z)/10.)));
        float a=rip(w.xz); vec2 e=vec2(.03,0.); vec3 n=normalize(vec3((a-rip(w.xz+e.xy))*3.2,1.,(a-rip(w.xz+e.yx))*3.2)); vec3 v=normalize(cameraPosition-w);
        vec3 c=mix(vec3(.10,.52,.46),vec3(.012,.19,.24),smoothstep(0.,.34,d)); c=mix(c,vec3(.006,.085,.135),smoothstep(.3,1.,d)); c*=.72+.62*a; float fr=pow(1.-max(dot(n,v),0.),4.); c+=vec3(.42,.50,.46)*fr*.55;
        vec2 wp=w.xz+1.6*vec2(texture2D(cl,w.xz*.053).r,texture2D(cl,w.zx*.061+.3).r); wp=mat2(.83,.56,-.56,.83)*wp; float cr=.6*texture2D(cl,wp*vec2(.71,2.3)+vec2(t*.012,t*.024)).r+.5*texture2D(cl,mat2(.94,-.34,.34,.94)*wp*vec2(1.57,3.7)-vec2(t*.015,-t*.03)).r; c+=vec3(.24,.36,.34)*smoothstep(.60,.80,cr)*(.2+1.1*a)*(.35+.9*texture2D(cl,w.xz*.083-t*.002).r)*smoothstep(26.,8.,length(w.xz)); float s=max(dot(reflect(-sun,n),v),0.); c+=vec3(1.,.82,.5)*(pow(s,160.)*3.2+pow(s,22.)*.16);
        float ring=sin(d*150.-t*1.5+a*8.); c=mix(c,vec3(.93,.97,.9),smoothstep(.55,.95,ring)*smoothstep(.10,.004,d)*(.35+.9*a)*.8);
        c*=1.-.32*cloud(w.xz+vec2(-1.6,.5)); float far=smoothstep(11.,30.,length(w.xz-vec2(0.,2.))); c=mix(c,vec3(.62,.72,.62),far*.55); gl_FragColor=vec4(c,1.);
        #include <tonemapping_fragment>
        #include <colorspace_fragment>
      }`,
  })); sea.position.y = -0.004; scene.add(sea);

  // main road north to south, with traffic lights running along it
  const at = (ln, la) => { const u = X(ln) / W + 0.5; const v = Z(la) / D + 0.5; return Math.max(0.03, hs[clamp((v * C) | 0, 0, C - 1) * C + clamp((u * C) | 0, 0, C - 1)]); };
  const curve = new CatmullRomCurve3(ROAD.map(([a, b]) => new Vector3(X(a), at(a, b) + 0.05, Z(b)))); const road = new Mesh(new TubeGeometry(curve, 260, 0.022, 5), new MeshStandardMaterial({ color: '#fff0c8', roughness: 0.6, emissive: '#d99b3c', emissiveIntensity: 0.35 })); road.castShadow = true; scene.add(road);
  const cars = new InstancedMesh(new SphereGeometry(0.045, 8, 6), new MeshBasicMaterial({ color: '#fff6d2' }), 34); cars.frustumCulled = false; scene.add(cars);

  // clouds: soft lit puffs that drift with the wind
  const puff = paint(256, 256, (g, w, h) => { for (let i = 0; i < 70; i++) { const a = rnd() * 6.28; const r = Math.pow(rnd(), 0.7) * 74; const x = w / 2 + Math.cos(a) * r * 1.25; const y = h / 2 + Math.sin(a) * r * 0.62; const s = 16 + rnd() * 30; const q = g.createRadialGradient(x, y, 0, x, y, s); const l = 214 + (h / 2 - y) * 0.36; q.addColorStop(0, `rgba(${l + 20},${l + 14},${l},.30)`); q.addColorStop(1, `rgba(${l},${l},${l},0)`); g.fillStyle = q; g.fillRect(0, 0, w, h); } });
  const clouds = Array.from({ length: 26 }, (_, i) => { const s = new Sprite(new SpriteMaterial({ map: puff, transparent: true, opacity: 0.8, depthWrite: false, rotation: (rnd() - 0.5) * 0.4 })); const k = 1.5 + rnd() * 2.2; s.scale.set(k * 1.5, k, 1); s.position.set((rnd() - 0.5) * 30, 1.7 + rnd() * 1.4, i % 3 ? -10 + rnd() * 6 : -9 + rnd() * 17); s.userData.v = 0.004 + rnd() * 0.005; scene.add(s); return s; });

  // pins
  const red = new Color('#ff5b45'); const jade = new Color('#0b8f6c'); const brass = new MeshStandardMaterial({ color: '#e8c06a', roughness: 0.3, metalness: 0.75 });
  const bare = (g) => { g.deleteAttribute('uv'); return g; };
  const headGeo = mergeGeometries([bare(new SphereGeometry(0.21, 28, 20)), bare(new ConeGeometry(0.17, 0.42, 28, 1, true).rotateX(Math.PI).translate(0, -0.27, 0))]);
  const hot = Array.from({ length: 8 }, (_, i) => {
    const o = new Group(); o.userData = { i }; const stem = new Mesh(new CylinderGeometry(0.02, 0.028, 1, 10).translate(0, 0.5, 0), brass); const head = new Mesh(headGeo, new MeshStandardMaterial({ color: jade, roughness: 0.22, metalness: 0.1, emissive: jade, emissiveIntensity: 0.25 })); const eye = new Mesh(new SphereGeometry(0.085, 16, 12), new MeshStandardMaterial({ color: '#fffdf2', roughness: 0.4, emissive: '#fff3c4', emissiveIntensity: 0.4 })); eye.position.set(0.03, 0.05, 0.16); head.add(eye); const foot = new Mesh(new TorusGeometry(0.1, 0.022, 8, 28).rotateX(Math.PI / 2), brass); foot.position.y = 0.03;
    const ring = new Mesh(new RingGeometry(0.86, 1, 48).rotateX(-Math.PI / 2), new MeshBasicMaterial({ color: '#fff2c0', transparent: true, depthWrite: false })); ring.position.y = 0.09; const ring2 = ring.clone(); ring2.material = ring.material.clone(); stem.castShadow = head.castShadow = true;
    const zone = new Mesh(new CylinderGeometry(0.5, 0.45, 1, 10).translate(0, 0.5, 0), new MeshBasicMaterial({ transparent: true, opacity: 0, depthWrite: false })); const grab = new Mesh(new SphereGeometry(0.55, 10, 8), zone.material); head.add(grab); o.add(stem, head, foot, ring, ring2, zone); Object.assign(o.userData, { stem, head, ring, ring2, zone, h: 1, up: 0, grow: 0 }); o.visible = false; scene.add(o); return o;
  });
  const dots = new InstancedMesh(mergeGeometries([tint(new CylinderGeometry(0.05, 0.05, 0.05, 14), '#e8c06a'), tint(new SphereGeometry(0.05, 14, 10).translate(0, 0.06, 0), '#fff7df')]), new MeshStandardMaterial({ vertexColors: true, roughness: 0.35, metalness: 0.2 }), 400); dots.count = 0; dots.castShadow = true; dots.frustumCulled = false; scene.add(dots);

  // compass rose lying on the East Sea, and small sailing boats
  const rose = new Mesh(new PlaneGeometry(2.6, 2.6).rotateX(-Math.PI / 2), new MeshBasicMaterial({ transparent: true, opacity: 0.55, depthWrite: false, map: paint(512, 512, (g) => { g.translate(256, 256); g.strokeStyle = g.fillStyle = '#fff3cf'; g.lineWidth = 3; for (const r of [150, 162, 232]) { g.beginPath(); g.arc(0, 0, r, 0, 7); g.stroke(); } for (let i = 0; i < 72; i++) { g.save(); g.rotate((i * Math.PI) / 36); g.fillRect(-1.5, -232, 3, i % 6 ? 10 : 24); g.restore(); } for (let i = 0; i < 8; i++) { g.save(); g.rotate((i * Math.PI) / 4); const l = i % 2 ? 118 : 205; g.beginPath(); g.moveTo(0, -l); g.lineTo(i % 2 ? 16 : 26, -20); g.lineTo(0, 0); g.closePath(); g.fill(); g.beginPath(); g.moveTo(0, -l); g.lineTo(i % 2 ? -16 : -26, -20); g.lineTo(0, 0); g.closePath(); g.stroke(); g.restore(); } }) })); rose.position.set(8.6, 0.02, 0.9); scene.add(rose);
  // names of the two archipelagos: same size on screen whatever the window, always above clouds and boats
  const names = [['Quần đảo Hoàng Sa', 112.05, 15.35], ['Quần đảo Trường Sa', 113.35, 12.35]].map(([text, a, b]) => {
    const map = paint(1024, 220, (g) => { g.textAlign = 'center'; g.lineJoin = 'round'; g.strokeStyle = 'rgba(3,34,48,.82)'; g.fillStyle = '#fffaf0'; for (const [q, y, f] of [[text, 96, "700 84px 'Be Vietnam Pro', 'Segoe UI', sans-serif"], ['Việt Nam', 184, "600 62px 'Be Vietnam Pro', 'Segoe UI', sans-serif"]]) { g.font = f; g.lineWidth = 16; g.strokeText(q, 512, y); g.fillText(q, 512, y); } });
    const s = new Sprite(new SpriteMaterial({ map, transparent: true, depthTest: false, depthWrite: false, sizeAttenuation: false, toneMapped: false })); s.renderOrder = 20; s.position.set(X(a), 0.05, Z(b)); scene.add(s); return s;
  }); const px = new Vector2();
  const boats = [0, 1, 2].map((i) => { const o = new Group(); const sail = new BufferGeometry(); sail.setAttribute('position', new BufferAttribute(new Float32Array([0, 0.06, 0, 0, 0.5, 0, 0.24, 0.1, 0.05, 0, 0.06, 0, 0, 0.42, 0, -0.17, 0.09, 0.03]), 3)); sail.computeVertexNormals(); const s = new Mesh(sail, new MeshStandardMaterial({ color: i === 1 ? '#c8553d' : '#fff4dc', side: 2, roughness: 0.8 })); const hull = new Mesh(new SphereGeometry(0.17, 16, 8, 0, 6.3, Math.PI / 2, Math.PI / 2).scale(1.5, 0.55, 0.5).translate(0, 0.07, 0), new MeshStandardMaterial({ color: '#6b4327', roughness: 0.7, side: 2 })); s.castShadow = hull.castShadow = true; o.add(s, hull); o.userData = { a: i * 2.1, x: [4.6, 6.6, 3.2][i], z: [1.4, 3.1, 5.6][i], r: 0.7 + i * 0.3 }; scene.add(o); return o; });

  const m = new Matrix4(); const p = new Vector3(); let seen = 0;
  return {
    eye: [2.4, 15.0, 15.0], look: [1.9, 0, 0.15], fov: 36, aspect: 1.0, sway: 1.1, hot,
    /** { pins: [{ lng, lat, value, bad }] (8 at most), dots: [[lng, lat]] } */
    setData(d) {
      const pins = (d?.pins || []).slice(0, 8); const top = Math.max(1, ...pins.map((q) => q.value));
      hot.forEach((o, i) => { const q = pins[i]; o.visible = !!q; if (!q) return; const u = o.userData; u.h = 0.55 + 1.5 * Math.sqrt(q.value / top); o.position.set(X(q.lng), at(q.lng, q.lat), Z(q.lat)); u.head.material.color.copy(q.bad ? red : jade); u.head.material.emissive.copy(q.bad ? red : jade); });
      const list = (d?.dots || []).slice(0, 400); list.forEach(([a, b], i) => dots.setMatrixAt(i, m.makeTranslation(X(a), at(a, b) + 0.02, Z(b)))); dots.count = list.length; dots.instanceMatrix.needsUpdate = true; redraw();
    },
    update(t, dt, { open, live, mouse }) {
      if (camera.aspect !== seen) { seen = camera.aspect; camera.view = seen > 1.35 ? { enabled: true, fullWidth: 1, fullHeight: 1, offsetX: -0.13, offsetY: 0, width: 1, height: 1 } : null; camera.updateProjectionMatrix(); }
      time.value = t; let moved = false; gl.getSize(px); { const phone = px.x < 500; /* smaller and a little to the left, so the names stay whole on a phone */ const h = ((phone ? 36 : 44) / Math.max(1, px.y)) * 2 * Math.tan((camera.fov * Math.PI) / 360); names.forEach((n) => { n.center.x = phone ? 0.6 : 0.5; n.scale.set(h * 1024 / 220, h, 1); }); }
      hot.forEach((o, i) => { if (!o.visible) return; const u = o.userData; u.up += ((open === i ? 1 : 0) - u.up) * 0.14 * dt; if (u.grow < 1) { u.grow = Math.min(1, u.grow + 0.014 * dt); moved = true; } const g = 1 - Math.pow(1 - u.grow, 3); const h = u.h * g; u.stem.scale.y = h + 0.01; u.zone.scale.y = h + 0.5; u.head.position.y = h + 0.42 + Math.sin(t * 1.4 + i) * 0.035 + u.up * 0.22; u.head.scale.setScalar(1 + u.up * 0.45); u.head.rotation.y = Math.sin(t * 0.5 + i) * 0.25; u.head.material.emissiveIntensity = 0.25 + u.up * 0.6; for (const [r, k] of [[u.ring, 0], [u.ring2, 0.5]]) { const q = (t * 0.32 + k + i * 0.13) % 1; r.scale.setScalar(0.1 + q * (0.55 + u.h * 0.22)); r.material.opacity = (1 - q) * 0.85; } });
      for (let i = 0; i < 34; i++) { const q = (i / 34 + t * (i % 2 ? 0.006 : -0.0075) + 1000) % 1; curve.getPointAt(q, p); cars.setMatrixAt(i, m.makeTranslation(p.x, p.y + 0.03, p.z)); } cars.instanceMatrix.needsUpdate = true;
      clouds.forEach((s) => { s.position.x += s.userData.v * dt; if (s.position.x > 16) s.position.x = -16; const near = live ? Math.hypot(s.position.x - mouse.x * 7, s.position.z + mouse.y * 6) : 9; const want = clamp((near - 0.8) / 3, 0.12, 1) * clamp((16 - Math.abs(s.position.x)) / 3, 0, 1) * (s.position.z > -4 ? 0.42 : 0.82); s.material.opacity += (want - s.material.opacity) * 0.05 * dt; }); // clouds part under the mouse
      boats.forEach((o) => { const u = o.userData; u.a += 0.0022 * dt; o.position.set(u.x + Math.cos(u.a) * u.r, Math.sin(t * 1.3 + u.a * 3) * 0.015, u.z + Math.sin(u.a) * u.r); o.rotation.set(Math.sin(t * 1.1 + u.a) * 0.07, -u.a - 1.57, Math.sin(t * 0.9) * 0.05); });
      if (moved && ((t * 10) | 0) % 2 === 0) redraw();
    },
  };
}
