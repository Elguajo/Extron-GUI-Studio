// The 2.06's vibration motor (12 Dec 2026). A small ERM motor behind a transistor: GPIO18 high — it runs. Its supply
// is the power chip's ALDO3 (the schematic's P1), which our lean rails keep off (pmu_rails, halo_touch.cpp): it is
// switched on only for a buzz and off again after it, so the idle watch costs nothing more.
// Strength = ALDO3's voltage (REG 0x94: 0.5 V + 0.1 V a step): an ERM's speed — and so its force and its pitch —
// follows the voltage; the pin is plain on/off (PWM 100 %) unless the command vib asks for a duty to compare.
// A buzz starts with a short kick at 3.3 V (a motor at rest is slow to spin up at a low voltage) — kick_ms.
// The steps run on an esp_timer (no task, no stack of its own). The board's sleep is not held: the firmware buzzes
// while the screen is on; an alarm out of sleep is the power core's work (docs/popkawatch-core.md).
#if defined(HALO_BOARD_AMOLED206)
#include <Arduino.h>
#include <esp_timer.h>

#include "Halo.h"
#include "halo_s3.h"

#define HV_FREQ 20000   // PWM, Hz (above hearing)
#define HV_BITS 10
#define HV_MAX_ON 3000  // ms: no single step longer (a stuck motor would drain the battery)
#define HV_KICK_MV 3300
#define HV_MIN_MV 1000
#define HV_TOP_MV 3300

static esp_timer_handle_t hv_tm;
static portMUX_TYPE hv_mux = portMUX_INITIALIZER_UNLOCKED;
static uint16_t hv_steps[16];
static volatile uint8_t hv_n, hv_i;
static volatile bool hv_on, hv_kicking, hv_rail;
static uint16_t hv_mv = 2800, hv_kick_ms = 25, hv_duty = 100;  // the buzz in force
static uint8_t hv_default = 70;
static bool hv_ready;

static uint8_t hv_code(int mv) {  // ALDO3: 0.5 V + 0.1 V a step, 0..30
  if (mv < 500) mv = 500;
  if (mv > 3500) mv = 3500;
  return (uint8_t)((mv - 500 + 50) / 100);
}
static void hv_volt(int mv) { ht_pmu_bits(0x94, hv_code(mv), 0x1F); }
static void hv_pin(bool on) { ledcWrite(HALO_PIN_MOTOR, on ? (hv_duty >= 100 ? (1 << HV_BITS) : hv_duty * (1 << HV_BITS) / 100) : 0); }
static void hv_power(bool on) {
  if (hv_rail == on) return;
  ht_pmu_bits(0x90, on ? 0x04 : 0, on ? 0 : 0x04);
  hv_rail = on;
}
static int hv_strength_mv(uint8_t s) {  // 1..100 → 1.0..3.3 V
  if (!s) s = hv_default;
  if (s > 100) s = 100;
  return HV_MIN_MV + (HV_TOP_MV - HV_MIN_MV) * (s - 1) / 99;
}

static void hv_arm(uint32_t ms) {
  esp_timer_stop(hv_tm);
  esp_timer_start_once(hv_tm, (uint64_t)(ms ? ms : 1) * 1000);
}
static void hv_finish() {
  hv_pin(false);
  hv_on = false, hv_kicking = false, hv_n = 0;
  hv_power(false);
}
static void hv_step() {  // step hv_i begins
  if (hv_i >= hv_n) return hv_finish();
  const bool on = !(hv_i & 1);
  uint32_t ms = hv_steps[hv_i];
  if (on) {
    if (ms > HV_MAX_ON) ms = HV_MAX_ON;
    const bool kick = hv_kick_ms && hv_mv < HV_KICK_MV && ms > hv_kick_ms;
    hv_volt(kick ? HV_KICK_MV : hv_mv);
    hv_pin(true), hv_on = true;
    if (kick) {
      hv_kicking = true;
      hv_steps[hv_i] = (uint16_t)(ms - hv_kick_ms);
      return hv_arm(hv_kick_ms);
    }
  } else {
    hv_pin(false), hv_on = false;
  }
  hv_i++;
  hv_arm(ms);
}
static void hv_tick(void *) {
  if (hv_kicking) {  // the kick's end: the step goes on at its own voltage
    hv_kicking = false;
    hv_volt(hv_mv);
    const uint32_t rest = hv_steps[hv_i];
    hv_i++;
    return hv_arm(rest);
  }
  hv_step();
}

static void hv_start(const uint16_t *steps, uint8_t n, int mv) {
  if (!hv_ready || !n) return;
  if (n > 16) n = 16;
  esp_timer_stop(hv_tm);
  hv_pin(false);
  memcpy(hv_steps, steps, n * sizeof(uint16_t));
  hv_n = n, hv_i = 0, hv_kicking = false, hv_mv = (uint16_t)mv;
  hv_power(true);
  hv_step();
}

void halo_vibe_pattern(const uint16_t *steps, uint8_t n, uint8_t strength) {
  hv_duty = 100;
  hv_start(steps, n, hv_strength_mv(strength));
}
void halo_vibe(uint16_t ms, uint8_t strength) { halo_vibe_pattern(&ms, 1, strength); }
void halo_vibe_stop() {
  if (!hv_ready) return;
  esp_timer_stop(hv_tm);
  hv_finish();
}
bool halo_vibe_busy() { return hv_n != 0; }
void halo_vibe_set_default(uint8_t s) { hv_default = s ? (s > 100 ? 100 : s) : 70; }

// ---- the commands (pробы) ----
// vib MS [MV] [DUTY] [KICK]  — one buzz: MS long, ALDO3 at MV millivolts (default the default strength's), PWM DUTY %
//                              (100 — plain on), KICK ms at 3.3 V first (0 — none)
// vib s N [MS]               — strength N (1..100) as the firmware will use it
// vib levels [MS]            — 1.2 … 3.3 V, one buzz each with a pause, the voltage logged first (the user feels)
// vib duty [MS]              — 3.3 V at 30…100 % PWM, the same way
// vib p NAME [S]             — the patterns: tick, click, double, long, notify, alarm, timer, ringA…ringE, ratchet
// vib off                    — stop; vib — what is in force
static const uint16_t P_TICK[] = {18}, P_CLICK[] = {35}, P_DOUBLE[] = {40, 110, 40}, P_LONG[] = {500},
                      P_NOTIFY[] = {60, 120, 160}, P_ALARM[] = {300, 200, 300, 200, 300, 900, 300, 200, 300, 200, 300},
                      P_TIMER[] = {120, 100, 120, 100, 120, 100, 600},
                      // the Timer's time-up candidates (studio/web/mockups/watch206-timer10.html), one cycle each
                      P_RA[] = {90, 140, 90, 140, 90}, P_RB[] = {70, 110, 180}, P_RC[] = {50, 250, 100, 200, 200, 150, 400},
                      P_RD[] = {400, 250, 400, 250, 400}, P_RE[] = {700},
                      P_RATCHET[] = {12, 70, 12, 70, 12, 70, 12, 70, 12, 70, 12, 70, 12, 70, 12};  // a drum's ticks
struct HvPat { const char *name; const uint16_t *s; uint8_t n; };
static const HvPat HV_PATS[] = {{"tick", P_TICK, 1},       {"click", P_CLICK, 1},   {"double", P_DOUBLE, 3},
                                {"long", P_LONG, 1},       {"notify", P_NOTIFY, 3}, {"alarm", P_ALARM, 11},
                                {"timer", P_TIMER, 7},     {"ringA", P_RA, 5},      {"ringB", P_RB, 3},
                                {"ringC", P_RC, 7},        {"ringD", P_RD, 5},      {"ringE", P_RE, 1},
                                {"ratchet", P_RATCHET, 15}};

static void hv_series(const int *mv, const int *duty, int n, int ms) {  // one buzz per entry, a pause between
  for (int k = 0; k < n; k++) {
    LOG("vib: %d of %d — %d.%d V, %d %%\n", k + 1, n, mv[k] / 1000, mv[k] % 1000 / 100, duty[k]);
    hv_duty = (uint16_t)duty[k];
    const uint16_t st = (uint16_t)ms;
    hv_start(&st, 1, mv[k]);
    vTaskDelay(pdMS_TO_TICKS(ms + 1500));
  }
  hv_duty = 100;
  LOG("vib: done\n");
}
static void hv_series_task(void *arg) {
  const int what = (int)(intptr_t)arg & 0xFF, ms = (int)(intptr_t)arg >> 8;
  if (what == 1) {
    static const int mv[] = {1200, 1600, 2000, 2400, 2800, 3300}, du[] = {100, 100, 100, 100, 100, 100};
    hv_series(mv, du, 6, ms);
  } else {
    static const int mv[] = {3300, 3300, 3300, 3300, 3300}, du[] = {30, 45, 60, 80, 100};
    hv_series(mv, du, 5, ms);
  }
  vTaskDelete(nullptr);
}

static void hv_command(const char *a) {
  while (*a == ' ') a++;
  if (!*a) {
    LOG("vib: %s, rail %s (0x90 = 0x%02x), ALDO3 code 0x%02x, default strength %d = %d mV, kick %d ms\n",
        hv_n ? "buzzing" : "idle", hv_rail ? "on" : "off", ht_pmu_rw(0x90, -1), ht_pmu_rw(0x94, -1), hv_default,
        hv_strength_mv(0), hv_kick_ms);
    return;
  }
  if (!strncmp(a, "off", 3)) return halo_vibe_stop(), (void)LOG("vib: off\n");
  if (!strncmp(a, "levels", 6) || !strncmp(a, "duty", 4)) {
    int ms = atoi(a + (a[0] == 'l' ? 6 : 4));
    if (ms <= 0) ms = 400;
    xTaskCreate(hv_series_task, "vib", 3072, (void *)(intptr_t)((ms << 8) | (a[0] == 'l' ? 1 : 2)), 2, nullptr);
    return;
  }
  if (!strncmp(a, "kick", 4)) {
    hv_kick_ms = (uint16_t)atoi(a + 4);
    return (void)LOG("vib: kick %d ms\n", hv_kick_ms);
  }
  if (!strncmp(a, "def", 3)) {
    halo_vibe_set_default((uint8_t)atoi(a + 3));
    return (void)LOG("vib: default strength %d = %d mV\n", hv_default, hv_strength_mv(0));
  }
  if (a[0] == 's' && a[1] == ' ') {
    int s = 0, ms = 0;
    sscanf(a + 2, "%d %d", &s, &ms);
    LOG("vib: strength %d = %d mV, %d ms\n", s, hv_strength_mv((uint8_t)s), ms ? ms : 300);
    return halo_vibe(ms ? ms : 300, (uint8_t)(s < 1 ? 1 : s));
  }
  if (a[0] == 'p' && a[1] == ' ') {
    char name[12] = "";
    int s = 0;
    sscanf(a + 2, "%11s %d", name, &s);
    for (const HvPat &p : HV_PATS)
      if (!strcmp(p.name, name)) return halo_vibe_pattern(p.s, p.n, (uint8_t)s), (void)LOG("vib: pattern %s\n", name);
    return (void)LOG("vib: patterns — tick click double long notify alarm timer ringA ringB ringC ringD ringE ratchet\n");
  }
  int ms = 0, mv = 0, duty = 100, kick = -1;
  sscanf(a, "%d %d %d %d", &ms, &mv, &duty, &kick);
  if (ms <= 0) return (void)LOG("vib MS [MV] [DUTY] [KICK] | s N [MS] | levels [MS] | duty [MS] | p NAME [S] | kick MS | def S | off\n");
  const uint16_t keep = hv_kick_ms;
  if (kick >= 0) hv_kick_ms = (uint16_t)kick;
  hv_duty = (uint16_t)(duty < 1 ? 1 : duty > 100 ? 100 : duty);
  const uint16_t st = (uint16_t)ms;
  hv_start(&st, 1, mv ? mv : hv_strength_mv(0));
  LOG("vib: %d ms at %d mV, %d %%, kick %d ms\n", ms, mv ? mv : hv_strength_mv(0), hv_duty, hv_kick_ms);
  hv_kick_ms = keep;  // (the step already took it; the duty stays till the next vib)
}

void hv_begin() {
  if (hv_ready) return;
  if (!ledcAttach(HALO_PIN_MOTOR, HV_FREQ, HV_BITS)) {
    LOG("vib: no PWM channel for the motor\n");
    return;
  }
  ledcWrite(HALO_PIN_MOTOR, 0);
  const esp_timer_create_args_t ta = {hv_tick, nullptr, ESP_TIMER_TASK, "halo_vib", false};
  if (esp_timer_create(&ta, &hv_tm) != ESP_OK) return;
  hv_ready = true;
  halo_command("vib", hv_command);
}
#endif
