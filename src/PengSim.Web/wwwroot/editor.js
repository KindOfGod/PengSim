const $ = selector => document.querySelector(selector);
const form = $("#form");
let schema;
let loadedCode = "";
let encodeTimer;
let revision = 0;

function setTheme(light) {
  document.documentElement.classList.toggle("light", light);
  const next = light ? "dark" : "light";
  const button = $("#theme");
  button.title = "Switch to " + next + " mode";
  button.setAttribute("aria-label", button.title);
}

function initTheme() {
  try {
    setTheme(localStorage.getItem("pengsim-theme") === "light");
  } catch {
    setTheme(false);
  }
  $("#theme").addEventListener("click", () => {
    const light = !document.documentElement.classList.contains("light");
    setTheme(light);
    try {
      localStorage.setItem("pengsim-theme", light ? "light" : "dark");
    } catch {
      // The current page can still switch themes when storage is blocked.
    }
  });
}

async function post(path, body) {
  const response = await fetch(path, { method: "POST", headers: { "Content-Type": "application/json" }, body: JSON.stringify(body) });
  const json = await response.json();
  if (!response.ok) {
    throw new Error(json.error ?? response.statusText);
  }
  return json;
}

function option(value, text) {
  const element = document.createElement("option");
  element.value = value;
  element.textContent = text;
  return element;
}

function numberInput(name, value, step) {
  const label = document.createElement("label");
  label.textContent = name;
  const input = document.createElement("input");
  input.type = "number";
  input.step = step;
  input.value = value;
  label.append(input);
  return label;
}

function kindInfo(name) {
  return schema.kinds.find(kind => kind.name === name);
}

function renderHyperparameters(values) {
  const box = $("#hyperparameters");
  box.replaceChildren(...values.map((value, index) => numberInput(schema.hyperparameterNames[index], value, 1)));
  box.querySelectorAll("input").forEach(input => input.min = 0);
}

function factorScale(key, slider) {
  const scale = document.createElement("div");
  scale.className = "factor-scale";
  scale.id = key + "-scale";
  slider.setAttribute("aria-describedby", scale.id);

  const ticks = document.createElement("div");
  ticks.className = "ticks";
  ticks.setAttribute("aria-hidden", "true");
  const intervals = Math.round((slider.max - slider.min) / slider.step);
  for (let index = 0; index <= intervals; index++) {
    ticks.append(document.createElement("i"));
  }

  const labels = document.createElement("div");
  labels.className = "scale-labels";
  const ends = key === "windSpeed" ? ["Calm", "Storm"] : ["Comfortable", "Extremely cold"];
  for (const text of [ends[0], "Normal", ends[1]]) {
    const label = document.createElement("div");
    label.textContent = text;
    labels.append(label);
  }
  scale.append(ticks, labels);
  return scale;
}

function renderEnvironment(key, environment) {
  const box = document.querySelector(`[data-env=${key}]`);
  const select = document.createElement("select");
  select.setAttribute("aria-label", box.firstElementChild.textContent + " function");
  schema.environmentKinds.forEach(kind => select.append(option(kind.name, kind.name.toLowerCase())));
  select.value = environment.kind;
  const kind = schema.environmentKinds.find(item => item.name === environment.kind);
  const inputs = kind.coefficients.map((info, index) =>
    numberInput(info.label, environment.coefficients[index] ?? 0, info.isValue ? 0.01 : 1));
  const isFactor = key !== "windDirection";
  const controls = [box.firstElementChild, select, ...inputs];
  if (isFactor && kind.name === "Constant") {
    const value = inputs[0].querySelector("input");
    value.min = 0;
    value.max = 2;
    value.required = true;
    const slider = document.createElement("input");
    slider.type = "range";
    slider.min = value.min;
    slider.max = value.max;
    slider.step = "0.1";
    slider.value = value.value;
    slider.setAttribute("aria-label", box.firstElementChild.textContent);
    slider.addEventListener("input", () => value.value = slider.value);
    value.addEventListener("input", () => slider.value = value.value);
    controls.push(slider, factorScale(key, slider));
  }
  select.addEventListener("change", () => {
    const next = schema.environmentKinds.find(item => item.name === select.value);
    const defaults = next.coefficients.map((info, index) => {
      if (info.isValue) {
        return isFactor && (index === 0 || next.name === "Step") ? 1 : 0;
      }
      return info.label === "shift steps" ? 0 : 10;
    });
    renderEnvironment(key, { kind: select.value, coefficients: defaults });
    box.querySelector("select").focus();
    scheduleEncode();
  });
  box.replaceChildren(...controls);
}

function readEnvironment(key) {
  const box = document.querySelector(`[data-env=${key}]`);
  return {
    kind: box.querySelector("select").value,
    coefficients: [...box.querySelectorAll("input[type=number]")].map(input => Number(input.value)),
  };
}

function fill(parameters) {
  for (const name of ["sideA", "sideB", "sideC", "penguins", "seed", "steps", "distribution", "kind"]) {
    form.elements[name].value = parameters[name];
  }
  renderHyperparameters(parameters.hyperparameters);
  ["windDirection", "windSpeed", "temperature"].forEach(key => renderEnvironment(key, parameters[key]));
  form.hidden = false;
}

function read() {
  const number = name => Number(form.elements[name].value);
  return {
    sideA: number("sideA"), sideB: number("sideB"), sideC: number("sideC"),
    penguins: number("penguins"),
    distribution: form.elements.distribution.value,
    kind: form.elements.kind.value,
    hyperparameters: [...$("#hyperparameters").querySelectorAll("input")].map(input => Number(input.value)),
    seed: number("seed"),
    steps: number("steps"),
    windDirection: readEnvironment("windDirection"),
    windSpeed: readEnvironment("windSpeed"),
    temperature: readEnvironment("temperature"),
  };
}

function showCode(code) {
  const before = loadedCode.split("y");
  const output = $("#output");
  output.replaceChildren();
  code.split("y").forEach((segment, index) => {
    if (index > 0) {
      output.append("y");
    }
    output.append(segment === before[index] ? segment : Object.assign(document.createElement("mark"), { textContent: segment }));
  });
  $("#copy").disabled = false;
  $("#error").textContent = "";
}

function beginEdit() {
  clearTimeout(encodeTimer);
  $("#copy").disabled = true;
  $("#copy span").textContent = "Copy";
  return ++revision;
}

function scheduleEncode() {
  const edit = beginEdit();
  encodeTimer = setTimeout(async () => {
    try {
      if (!form.checkValidity()) {
        $("#error").textContent = "Check the highlighted values before copying the code.";
        return;
      }
      const result = await post("/api/encode", read());
      if (edit === revision) {
        showCode(result.code);
      }
    } catch (error) {
      if (edit === revision) {
        $("#error").textContent = error.message;
      }
    }
  }, 200);
}

async function load() {
  const edit = beginEdit();
  $("#loadError").textContent = "";
  try {
    const code = $("#input").value.trim();
    const parameters = await post("/api/decode", { code });
    if (edit !== revision) {
      return;
    }
    loadedCode = code;
    fill(parameters);
    showCode(code);
  } catch (error) {
    if (edit === revision) {
      $("#loadError").textContent = error.message;
    }
  }
}

async function copyCode() {
  const edit = revision;
  try {
    await navigator.clipboard.writeText($("#output").textContent);
    if (edit === revision) {
      $("#copy span").textContent = "Copied!";
      $("#error").textContent = "";
    }
  } catch {
    $("#error").textContent = "Clipboard access unavailable. Select the code and copy it manually.";
  }
}

async function start() {
  schema = await (await fetch("/api/schema")).json();
  schema.distributions.forEach(name => form.elements.distribution.append(option(name, name.toLowerCase())));
  schema.kinds.forEach(kind => form.elements.kind.append(option(kind.name, `${kind.number} ${kind.name}`)));
  form.addEventListener("input", scheduleEncode);
  form.elements.kind.addEventListener("change", () => {
    renderHyperparameters(kindInfo(form.elements.kind.value).defaults);
    scheduleEncode();
  });
  $("#randomSeed").addEventListener("click", () => {
    form.elements.seed.value = Math.floor(Math.random() * 65536);
    scheduleEncode();
  });
  $("#load").addEventListener("click", load);
  $("#input").addEventListener("keydown", event => event.key === "Enter" && load());
  $("#copy").addEventListener("click", copyCode);
  const fromUrl = new URLSearchParams(location.search).get("code");
  $("#input").value = fromUrl ?? "64y64y64y1F4y2y1z2z1zFz4y3039y2710y0z6978y0z64y0z64";
  await load();
}

initTheme();
start().catch(() => {
  $("#loadError").textContent = "Could not load the parameter schema. Check the server and reload.";
});
