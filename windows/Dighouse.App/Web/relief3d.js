// The ground around a find in 3D: the 120 m square find_views saves as a grid of heights, lit from one side, with a
// person 1.70 m tall standing at the find for scale. Drag to turn it, scroll to come closer. The app sends the grid and
// how to draw it; the page sends nothing back.
import * as THREE from "./three/three.module.js";
import { OrbitControls } from "./three/OrbitControls.js";

const app = window.chrome.webview;
const renderer = new THREE.WebGLRenderer({ antialias: true });
renderer.setPixelRatio(window.devicePixelRatio);
document.body.appendChild(renderer.domElement);
const scene = new THREE.Scene();
// A narrow lens from further back: the whole square fits, so the ruler at a near corner is in view, and upright
// things such as the ruler and the post stay upright instead of leaning out at the edges.
const camera = new THREE.PerspectiveCamera(34, 1, 0.5, 2000);
const controls = new OrbitControls(camera, renderer.domElement);
controls.enableDamping = true;
let surface = null, exaggerate = 2, light = 315;

function height(i, j) {
  const s = surface;
  return s.z[Math.min(Math.max(j, 0), s.ny - 1) * s.nx + Math.min(Math.max(i, 0), s.nx - 1)];
}

function build() {
  scene.clear();
  if (!surface) return;
  const s = surface, ex = exaggerate;
  const dx = s.width / (s.nx - 1), dz = s.depth / (s.ny - 1);
  const positions = new Float32Array(s.nx * s.ny * 3);
  for (let j = 0; j < s.ny; j++) for (let i = 0; i < s.nx; i++) {
    const k = (j * s.nx + i) * 3;
    positions[k] = i * dx - s.width / 2; positions[k + 1] = height(i, j) * ex; positions[k + 2] = j * dz - s.depth / 2;
  }
  const indices = [];
  for (let j = 0; j < s.ny - 1; j++) for (let i = 0; i < s.nx - 1; i++) {
    const a = j * s.nx + i, b = a + 1, c = a + s.nx, d = c + 1;
    indices.push(a, c, b, b, c, d);
  }
  const ground = new THREE.BufferGeometry();
  ground.setAttribute("position", new THREE.BufferAttribute(positions, 3));
  ground.setIndex(indices);
  ground.computeVertexNormals();
  scene.add(new THREE.Mesh(ground, new THREE.MeshLambertMaterial({ color: 0x9e9e9e, side: THREE.DoubleSide })));

  // A person at the find, as tall as the heights are drawn.
  const fi = Math.floor(s.find[0] * (s.nx - 1)), fj = Math.floor(s.find[1] * (s.ny - 1));
  const post = new THREE.Mesh(new THREE.CylinderGeometry(0.3, 0.3, 1.7 * ex, 12), new THREE.MeshBasicMaterial({ color: 0xffffff }));
  post.position.set(fi * dx - s.width / 2 + 6, height(fi + Math.floor(6 / dx), fj) * ex + 0.85 * ex, fj * dz - s.depth / 2);
  scene.add(post);

  // A ruler just outside the lower of the two near corners, from the lowest ground to the highest, a tick every metre
  // (every 5 m on steep ground), at the same height scale.
  const top = Math.max(1, Math.ceil(Math.max(...s.z))), step = top > 12 ? 5 : 1;
  const left = height(0, s.ny - 1) <= height(s.nx - 1, s.ny - 1);
  const rx = left ? -s.width / 2 - 2 : s.width / 2 + 2, rz = s.depth / 2 + 2;
  const mark = new THREE.MeshBasicMaterial({ color: 0xd9d9d9 });
  const pole = new THREE.Mesh(new THREE.CylinderGeometry(0.15, 0.15, top * ex, 8), mark);
  pole.position.set(rx, top * ex / 2, rz);
  scene.add(pole);
  for (let metre = 0; metre <= top; metre += step) {
    const tick = new THREE.Mesh(new THREE.BoxGeometry(1.6, 0.12, 0.12), mark);
    tick.position.set(rx + (left ? -0.8 : 0.8), metre * ex, rz);
    scene.add(tick);
  }

  // A low light, as in a hillshade: shapes a few tens of centimetres high cast a shadow.
  const az = light * Math.PI / 180, low = Math.PI / 7;
  const sun = new THREE.DirectionalLight(0xffffff, 2.6);
  sun.position.set(-Math.cos(low) * Math.sin(az) * 300, Math.sin(low) * 300, Math.cos(low) * Math.cos(az) * 300);
  scene.add(sun);
  scene.add(new THREE.AmbientLight(0xffffff, 0.3));
}

function fit() {
  const w = window.innerWidth, h = window.innerHeight;
  renderer.setSize(w, h);
  camera.aspect = w / Math.max(h, 1);
  camera.updateProjectionMatrix();
}
window.addEventListener("resize", fit);
fit();

function frame() { controls.update(); renderer.render(scene, camera); requestAnimationFrame(frame); }
requestAnimationFrame(frame);

app.addEventListener("message", e => {
  const m = e.data;
  if (!m || typeof m !== "object") return;
  if (m.kind === "surface") {
    surface = m;
    scene.background = new THREE.Color(m.background);
    camera.position.set(0, m.width * 1.0, m.depth * 1.75);
    controls.target.set(0, 0, 0);
    build();
  } else if (m.kind === "draw") {
    exaggerate = m.exaggerate;
    light = m.light;
    build();
  }
});
