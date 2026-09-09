# SPDX-License-Identifier: Apache-2.0
# Copyright (c) 2026 Amir Farhadi
"""
Field Intake and Normalization Agent for Apex Maritime HSE Intelligence
"""

import re
import uuid
from datetime import datetime
from typing import Dict, Optional

from src.models.hse_entities import RawFieldObservation


class IntakeAgent:
    """
    Parses unstructured text, voice transcripts, or field log snippets
    into structured RawFieldObservation payloads.
    """

    def parse_field_note(
        self,
        raw_text: str,
        project_name: Optional[str] = None,
        subcontractor_name: Optional[str] = None,
        deck_zone: Optional[str] = None,
        immediate_action: Optional[str] = None,
        reporter: str = "Field HSE Supervisor",
    ) -> RawFieldObservation:
        """
        Extracts candidate safety attributes from raw text inputs.
        """
        obs_id = str(uuid.uuid4())[:8]
        now_iso = datetime.utcnow().isoformat() + "Z"

        # Regex heuristics for unstructured inputs
        proj = project_name
        if not proj:
            proj_match = re.search(r"(?:Project|Hull|Vessel):\s*([^\n,;]+)", raw_text, re.IGNORECASE)
            proj = proj_match.group(1).strip() if proj_match else "Hull S-1048"

        sub = subcontractor_name
        if not sub:
            sub_match = re.search(r"(?:Subcontractor|Sub|Vendor|Trade):\s*([^\n,;]+)", raw_text, re.IGNORECASE)
            sub = sub_match.group(1).strip() if sub_match else "Nordic Marine Electrical Oy"

        zone = deck_zone
        if not zone:
            zone_match = re.search(r"(?:Deck|Location|Zone|Area):\s*([^\n,;]+)", raw_text, re.IGNORECASE)
            zone = zone_match.group(1).strip() if zone_match else "Deck 4 Galley Area"

        action = immediate_action
        if not action:
            action_match = re.search(r"(?:Action Taken|Corrective Action|Remedy|Immediate Action):\s*([^\n]+)", raw_text, re.IGNORECASE)
            action = action_match.group(1).strip() if action_match else ""

        return RawFieldObservation(
            observation_id=obs_id,
            timestamp=now_iso,
            project_name=proj,
            subcontractor_name=sub,
            deck_zone=zone,
            raw_text=raw_text,
            immediate_action=action,
            reported_by=reporter,
        )
