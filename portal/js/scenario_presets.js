// SPDX-License-Identifier: Apache-2.0
// Copyright (c) 2026 Amir Farhadi

/**
 * Shipyard scenario presets for immediate demonstration and verification.
 * Corresponds to standard evaluation batteries documented in the repository.
 */
export const SCENARIO_PRESETS = [
  {
    id: "scenario-a",
    name: "Scenario A: Lost Time Incident (LTI)",
    badge: "Lagging KPI",
    badgeClass: "badge-lagging",
    project: "Hull S-1048 Modular Outfitting",
    subcontractor: "Sub 2",
    subcontractorLabel: "Sub 2 (Nordic Marine Electrical)",
    deck: "Deck 5",
    immediateAction: "Barricaded area, cleaned oil spill with absorbents, accompanied worker to clinic.",
    monthIndex: 9,
    rawText: "Yesterday on Deck 5 (Hull S-1048 Modular Outfitting), a subcontractor worker from 'Sub 2' slipped on oil residue, fell onto a pipe, and suffered a fractured wrist. He was taken to the hospital clinic and the physician stated he cannot work for at least 3 days. The area was barricaded and the oil was cleaned up with absorbents.",
    expected: {
      category: "Lagging",
      kpiField: "lost_time_incidents",
      targetCell: "Sub 2!P14",
      sopCitation: "APEX-SOP-001 Section 4.2.1",
      isoStandard: "ISO 45001:2018 Clause 10.2",
      hierarchy: "AdministrativeControls",
      severity: "High"
    }
  },
  {
    id: "scenario-b",
    name: "Scenario B: First Aid Non-Recordable Boundary",
    badge: "Non-Recordable",
    badgeClass: "badge-leading",
    project: "Hull S-1048 Modular Outfitting",
    subcontractor: "Sub 1",
    subcontractorLabel: "Sub 1 (Baltic Insulation)",
    deck: "Deck 3",
    immediateAction: "Used eyewash station to flush dust, nurse applied sterile saline wash. Worker resumed duty immediately.",
    monthIndex: 9,
    rawText: "Subcontractor worker on Deck 3 experienced mild eye irritation from airborne insulation dust while installing rockwool batts. On-site first-aid nurse flushed the eye with sterile saline solution for two minutes. No medical prescription or stitches required, no lost work time; worker returned to work immediately with upgraded sealed goggles.",
    expected: {
      category: "Lagging",
      kpiField: "first_aid",
      targetCell: "Sub 1!L14",
      sopCitation: "APEX-SOP-001 Section 4.2.4",
      isoStandard: "ISO 45001:2018 Clause 8.1.2",
      hierarchy: "PersonalProtectiveEquipment",
      severity: "Low"
    }
  },
  {
    id: "scenario-c",
    name: "Scenario C: Scaffolding Missing Inspection Tag",
    badge: "Leading Hazard",
    badgeClass: "badge-leading",
    project: "Hull S-1048 Modular Outfitting",
    subcontractor: "Sub 4",
    subcontractorLabel: "Sub 4 (Atlantic Scaffolding)",
    deck: "Deck 6",
    immediateAction: "Issued Stop Work order on scaffold tower until competent person scaffold tag inspection completed.",
    monthIndex: 9,
    rawText: "During afternoon inspection on Deck 6, identified a mobile scaffold tower erected by Atlantic Scaffolding lacking the required daily green inspection tag and missing toe-boards on the working platform. Immediately red-tagged the scaffold, halted access, and notified scaffold foreman for recertification.",
    expected: {
      category: "Leading",
      kpiField: "hazard_observations",
      targetCell: "Sub 4!I14",
      sopCitation: "APEX-SOP-001 Section 4.3.2",
      isoStandard: "ISO 45001:2018 Clause 8.1.1",
      hierarchy: "EngineeringControls",
      severity: "Medium"
    }
  },
  {
    id: "scenario-d",
    name: "Scenario D: Scissor Lift Harness Anchor Bypass",
    badge: "Safety Walk",
    badgeClass: "badge-leading",
    project: "Hull S-1048 Modular Outfitting",
    subcontractor: "Sub 3",
    subcontractorLabel: "Sub 3 (Scandinavian Joinery)",
    deck: "Deck 7",
    immediateAction: "Halted scissor lift operation, required harness clip-in to engineered anchor point before resuming overhead duct work.",
    monthIndex: 9,
    rawText: "During morning safety walk on Deck 7, observed subcontractor workers operating an aerial scissor lift 4 meters high without harness lanyards clipped to engineered anchor points. Immediately stopped work, conducted 10-minute toolbox talk on working at heights, and confirmed clip-in before clearing resumption.",
    expected: {
      category: "Leading",
      kpiField: "safety_walks",
      targetCell: "Sub 3!K14",
      sopCitation: "APEX-SOP-001 Section 4.3.7",
      isoStandard: "ISO 45001:2018 Clause 8.1.2",
      hierarchy: "PersonalProtectiveEquipment",
      severity: "Low"
    }
  }
];

export const SUBCONTRACTOR_LIST = [
  { id: "Sub 1", name: "Sub 1 - Baltic Insulation Oy" },
  { id: "Sub 2", name: "Sub 2 - Nordic Marine Electrical" },
  { id: "Sub 3", name: "Sub 3 - Scandinavian Joinery Group" },
  { id: "Sub 4", name: "Sub 4 - Atlantic Marine Scaffolding" },
  { id: "Sub 5", name: "Sub 5 - Polar HVAC & Ducting" },
  { id: "Sub 6", name: "Sub 6 - Viking Maritime Piping" },
  { id: "Sub 7", name: "Sub 7 - Fjord Outfitting Specialists" },
  { id: "Sub 8", name: "Sub 8 - Baltic Fire & Safety Solutions" }
];
