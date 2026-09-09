<!-- SPDX-License-Identifier: Apache-2.0 -->
<!-- Copyright (c) 2026 Amir Farhadi -->

# APEX-SOP-002: Near-Miss, Hazard Observation and Incident Investigation Procedure

> **Document Identifier:** APEX-SOP-002  
> **Revision:** 01.00  
> **Effective Date:** 2026-09-01  
> **Review Cycle:** Annual  
> **Target Entity:** Apex Marine EPC Ltd. (Turku, Finland)  
> **Operational Scope:** Turnkey Outfitting Projects (Vessel Hull S-1048 & Drydock Operations)  
> **Governing Standards:** ISO 45001:2018 (Clause 10.2), Finnish Työturvallisuuslaki 738/2002, SPEK Guidelines  

---

## 1. Executive Purpose & Field Mandate

This procedure establishes the operational process for identifying, reporting, triaging, investigating, and closing out safety observations, near-misses, and workplace incidents across Apex Marine EPC outfitting areas.

Every individual working aboard Hull S-1048 holds the statutory authority and professional responsibility to intervene when witnessing unsafe work.

---

## 2. Core Definitions & Operational Classifications

Field records logged by supervisors must distinguish clearly between proactive observations and lagging incidents:

1. **Unsafe Condition:** A physical hazard, equipment defect, environmental deficiency, or lack of safeguarding that increases the risk of injury (e.g., missing handrails on a scaffold tower, unshielded deck opening, severed cable insulation).
2. **Unsafe Act:** Human behavior that violates established safety procedures, neglects mandatory PPE, or bypasses protective engineering controls (e.g., grinding without face shield, failing to tie off at heights, smoking outside designated zones).
3. **Near-Miss (Läheltä piti):** An unplanned event that did not cause injury or property damage, but where a slight alteration in timing, positioning, or physical conditions would have resulted in serious harm.
4. **Hierarchy of Controls:** The mandatory sequence for determining corrective actions:
   - **Level 1: Elimination:** Physically remove the hazard completely.
   - **Level 2: Substitution:** Replace the hazard with a non-hazardous material or lower-energy process.
   - **Level 3: Engineering Controls:** Isolate people from the hazard through physical barriers, ventilation, or interlocks.
   - **Level 4: Administrative Controls:** Alter working methods via permits, procedures, warnings, and training.
   - **Level 5: PPE:** Protect the individual worker with specialized safety equipment as the final line of defense.

---

## 3. The 7-Stage Observation Lifecycle

All observations submitted by field supervisors follow a rigid 7-stage lifecycle:

```
┌─────────────────────────────────────────────────────────────────────────────────────────┐
│                           THE 7-STAGE OBSERVATION LIFECYCLE                             │
├─────────────────────────────────────────────────────────────────────────────────────────┤
│ [1. Identification] ──► [2. Immediate Containment] ──► [3. Digital Field Logging]        │
│                                                                     │                   │
│ [6. TBT Sharing]   ◄── [5. Hierarchy of Controls]  ◄── [4. Risk Matrix Prioritization] │
│        │                                                                                │
│        ▼                                                                                │
│ [7. Physical Closeout Verification]                                                     │
└─────────────────────────────────────────────────────────────────────────────────────────┘
```

### Stage 1: Identification
A supervisor or tradesperson detects an unsafe act, defective condition, or near-miss on deck or in a modular accommodation compartment.

### Stage 2: Immediate Containment
The discovering observer takes immediate action to prevent injury:
* Halt work immediately if danger is imminent.
* Install temporary physical barriers or caution tape around open deck penetrations.
* Direct unauthorized workers away from hazardous zones.

### Stage 3: Digital Field Logging
Within the work shift, the observer submits a field note to the safety system containing:
* Precise location: Deck number (Decks 7-11), Fire Zone (1-5), Frame numbers, compartment type.
* Responsible trade subcontractor ID (`SUB-01` to `SUB-08`).
* Objective factual description without speculation.
* Initial corrective action taken on the spot.

### Stage 4: Risk Matrix Prioritization (5x5 Matrix)

The Safety Officer scores the potential severity and likelihood using the 5x5 Matrix:

| Consequence / Severity | Rare (1) | Unlikely (2) | Possible (3) | Likely (4) | Almost Certain (5) |
| :--- | :--- | :--- | :--- | :--- | :--- |
| **5 - Catastrophic** (Fatality / Permanent Loss) | Medium (5) | High (10) | High (15) | Critical (20) | Critical (25) |
| **4 - Major** (LTI / Extensive Hospitalization) | Low (4) | Medium (8) | High (12) | High (16) | Critical (20) |
| **3 - Moderate** (Medical Treatment / RWC) | Low (3) | Medium (6) | Medium (9) | High (12) | High (15) |
| **2 - Minor** (First Aid / Minor Property Loss) | Low (2) | Low (4) | Medium (6) | Medium (8) | High (10) |
| **1 - Insignificant** (Superficial Scratch) | Low (1) | Low (2) | Low (3) | Low (4) | Medium (5) |

* **Critical (Score 20-25):** Immediate work stoppage. Requires full Root Cause Analysis and Managing Director review before resumption.
* **High (Score 10-16):** Corrective action plan required within 24 hours. Daily audit until closed.
* **Medium (Score 5-9):** Corrective action required within 72 hours.
* **Low (Score 1-4):** Close on site or within 5 business days.

### Stage 5: 5-Why Root Cause Analysis & Control Selection
For all High and Critical events, the investigation team conducts a formal 5-Why analysis to identify underlying procedural or organizational failures. The team selects corrective actions adhering to Level 1, 2, or 3 of the Hierarchy of Controls before accepting administrative measures or PPE.

### Stage 6: Toolbox Talk Dissemination
The findings, root causes, and corrective actions are anonymized and summarized into a 1-page Safety Flash shared during next morning's 10-minute Toolbox Talk across all trade crews.

### Stage 7: Physical Closeout Verification
The Area Safety Officer conducts a physical inspection on site to verify that corrective actions are implemented and effective before changing the event status to `Closed` in `FIELD_EVENT_REGISTER`.

---

## 4. Mandatory Stop-Work Authority (Työn keskeytysoikeus)

Under Section 23 of the Finnish Occupational Safety and Health Act (*Työturvallisuuslaki 738/2002*), every employee and contractor holds the statutory right and obligation to interrupt work if it entails immediate and serious danger to life or health.

1. **Invocation:** The worker announces "STOP WORK" verbally to crew members and the subcontractor foreman.
2. **Protection against Retaliation:** No worker or subcontractor may suffer disciplinary action or financial penalty for exercising Stop-Work authority in good faith.
3. **Resumption:** Work may only resume once the Area Safety Officer has inspected the scene, verified corrective engineering controls, and issued written clearance.

---

## 5. Statutory Incident Notification Thresholds

In the event of a severe incident, the following statutory escalation sequence is mandatory:

| Event Classification | Statutory Agency to Notify | Maximum Notification Window |
| :--- | :--- | :--- |
| **Fatality or Severe Injury** | Finnish Police (112) & Regional State Administrative Agency (AVI) | **Immediate** (Within 2 hours) |
| **Environmental Spill > 50L** | Yard Fire Department & Port Authority | **Immediate** (Within 1 hour) |
| **Lost Time Incident (LTI)** | Tapaturmavakuutuskeskus (TVK) & Insurance Provider | Within 10 business days |
| **First Aid / Medical Treatment** | Internal Apex Marine Safety Register | Logged within current shift |

---

## 6. Document History & Revision Record

| Revision | Effective Date | Author / Title | Description of Change |
| :--- | :--- | :--- | :--- |
| **01.00** | 2026-09-01 | A. Farhadi / Lead Systems Architect | Initial baseline release for Apex Marine EPC turnkey operations. |
