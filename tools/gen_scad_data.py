import json
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
DATA = ROOT / "Assets/SCAD_NAV/Resources/Data"
DATA.mkdir(parents=True, exist_ok=True)

ROOMS = {
    "G": ["Probability", "Introduction to Research Methodology", "Operating System", "Advanced Machine Learning"],
    "F1": ["Natural Language Processing", "Hugging Face", "LLM APIs", "Retrieval Augmented Generation", "Big Data", "Cloud Computing"],
    "F2": ["Data Science", "German", "Tamil", "Object Oriented Programming System", "Foundation Maths", "Computer Networks", "Software Engineering", "Deep Learning"],
    "F3": ["Computational Mechanics of Material", "French", "Data Structure", "Engineering Material", "Optimization of Mechanical System", "Continuum Mechanism", "Statistics", "Computer Application"],
    "F4": ["Fundamental Maths", "Environmental Science", "English", "Bharatham", "Western Dance", "Yoga", "Visual Representation", "History and Theory of Architecture"],
    "F5": ["Hindi", "Environmental System", "Applied Maths", "Artificial Intelligence", "Music", "Structural System", "Architectural Drawing", "Building Construction and Materials"],
}
LABS = {
    "G": ["Python", "C Programming", "App Development", "Java", "HTML"],
    "F1": ["Machine Learning", "JavaScript", "TypeScript", "C#", "C++", "Go", "Rust"],
    "F2": ["Database Management System", "Cloud Computing", "Artificial Intelligence", "Data Science", "Introduction to Research Methodology", "Augmented Reality", "Advanced Machine Learning"],
    "F3": ["Full Stack Development", "Virtual Reality", "Natural Language Processing", "Computer Networks"],
    "F4": ["Website Development", "Swift", "Photography Lab", "Digital Tools"],
    "F5": ["Architectural Design Studio", "Interior Design", "Heritage Conservation", "Urban Design"],
}

# Measurements from the SCAD-side staircase are offset from the SCAD entrance by 9.36 m.
ROOM_DISTANCE = {
    "G": [34.25, 44.17, 54.17, 64.17],
    "F1": [18.36, 31.57, 47.00, 62.44, 78.08, 93.48],
    "F2": [9.36, 19.05, 33.88, 49.07, 64.25, 79.26, 94.36, 109.60],
    "F3": [9.36, 18.75, 32.94, 46.17, 59.38, 72.72, 86.18, 97.01],
    "F4": [9.36, 18.75, 32.94, 46.17, 59.38, 72.72, 86.18, 97.01],
    "F5": [9.36, 18.75, 32.94, 46.17, 59.38, 72.72, 86.18, 97.01],
}
LAB_DISTANCE = {
    "G": [29.28, 39.17, 49.17, 59.17, 69.17],
    "F1": [14.92, 20.39, 42.78, 51.20, 73.73, 82.19, 97.53],
    "F2": [15.06, 23.08, 44.96, 53.11, 75.40, 83.26, 98.33],
    "F3": [25.87, 38.87, 66.73, 77.28],
    "F4": [25.87, 38.87, 66.73, 77.28],
    "F5": [25.87, 38.87, 66.73, 77.28],
}
FLOORS = [("G", "Ground Floor", 0), ("F1", "First Floor", 1), ("F2", "Second Floor", 2),
          ("F3", "Third Floor", 3), ("F4", "Fourth Floor", 4), ("F5", "Fifth Floor", 5)]
STAIR_X = [("scad", "SCAD-side Staircase", 9.36), ("centre", "Centre Staircase", 58.15),
           ("sclas", "SCLAS-side Staircase", 93.41)]
LIFT_X = [("single", "Lift 1", 27.0), ("pair_a", "Lift 2A", 58.15), ("pair_b", "Lift 2B", 60.5)]

def slug(text):
    return re.sub(r"[^a-z0-9]+", "_", text.lower()).strip("_")

destinations = []
categories = [
    {"id": "classroom", "name": "Rooms", "icon": "school"},
    {"id": "laboratory", "name": "Laboratories", "icon": "science"},
    {"id": "faculty", "name": "Faculty & Staff", "icon": "person"},
    {"id": "facility", "name": "Facilities", "icon": "apartment"},
]

def add_dest(id_, name, category, floor, room, x, icon, description="", side="left", popular=False):
    if not description and category in ("classroom", "laboratory"):
        description = "Room and lab size supplied: 2.23 m wide × 5 m long. Subject: " + name
    if "Restroom" in name and not description:
        description = "Restroom dimensions supplied: 3.07 m wide × 5.23 m long."
    if "Staircase" in name:
        description = "Stair position supplied by the user; typical stair footprint 2.3 m × 5.46 m."
    if name == "Lift 1": description = "Single lift; supplied size 3.26 m × 2.79 m. Position is approximate."
    if name in ("Lift 2A", "Lift 2B"): description = "One of two attached lifts; combined supplied footprint 5.57 m × 3.5 m. Position is approximate."
    if name == "Staff Room": description = "Staff room; supplied size 3.47 m × 5.04 m. Position is approximate."
    if name == "SCAD Principal Room": description = "SCAD principal room; supplied size 4.71 m × 16.77 m. Position is approximate."
    if name == "SCLAS Principal Room": description = "SCLAS principal room; supplied size 4.71 m × 16.77 m. Position is approximate."
    if name == "Entrance Hall": description = "Open entrance hall; supplied size 9.36 m × 8.98 m."
    if "_stair_" in id_ or "_lift_" in id_:
        node_id = id_
    elif id_ == "g_scad_entrance":
        node_id = "G_scad_entrance"
    elif id_ == "g_sclas_entrance":
        node_id = "G_sclas_entrance"
    else:
        node_id = floor + "_door_" + id_
    destinations.append({
        "id": id_, "name": name, "category": category, "department": "SCAD Building",
        "roomNumber": room, "floorId": floor, "description": description or name,
        "icon": icon, "nodeId": node_id, "popular": popular,
        "tags": [name, room, floor, category, side, "SCAD", "SCLAS"]
    })

for floor_id, floor_name, level in FLOORS:
    room_prefix = "" if floor_id == "G" else str(level)
    for i, subject in enumerate(ROOMS[floor_id], 1):
        code = ("00" + str(i)) if floor_id == "G" else room_prefix + ("0" + str(i) if i < 10 else str(i))
        add_dest("room_" + code, subject, "classroom", floor_id, "Room " + code,
                 ROOM_DISTANCE[floor_id][i - 1], "school", "Scheduled subject: " + subject, popular=i == 1)
    for i, subject in enumerate(LABS[floor_id], 1):
        code = ("00" + str(i)) if floor_id == "G" else room_prefix + ("0" + str(i) if i < 10 else str(i))
        add_dest("lab_" + code, subject, "laboratory", floor_id, "Lab " + code,
                 LAB_DISTANCE[floor_id][i - 1], "science", "Laboratory: " + subject, popular=i == 1)

for floor_id, floor_name, level in FLOORS:
    for kind, name, x in STAIR_X:
        add_dest(f"{floor_id}_stair_{kind}", name, "facility", floor_id, name, x, "stairs", "Connects this floor to adjacent floors.", side="centre")
    for kind, name, x in LIFT_X:
        add_dest(f"{floor_id}_lift_{kind}", name, "facility", floor_id, name, x, "elevator", "Lift access between floors.", side="centre")
    add_dest(f"{floor_id}_restroom_women", "Women’s Restroom", "facility", floor_id, "Women’s Restroom", 17.36, "wc", "Women’s restroom; placed toward the SCAD entrance side.", side="right")
    add_dest(f"{floor_id}_restroom_men", "Men’s Restroom", "facility", floor_id, "Men’s Restroom", 87.95, "wc", "Men’s restroom; placed toward the SCLAS entrance side.", side="right")
    add_dest(f"{floor_id}_staff_room", "Staff Room", "faculty", floor_id, "Staff Room", 17.11, "groups", "Staff room near the women’s restroom; supplied size 3.47 m × 5.04 m. Position is approximate.", side="right")

add_dest("g_scad_pr", "SCAD Principal Room", "faculty", "G", "SCAD PR", 9.36, "person", side="left")
add_dest("g_sclas_pr", "SCLAS Principal Room", "faculty", "G", "SCLAS PR", 68.40, "person", side="left")
add_dest("g_open_hall", "Entrance Hall", "facility", "G", "Open Hall", 4.00, "meeting_room", side="right")
add_dest("g_scad_entrance", "SCAD Entrance", "facility", "G", "SCAD Entrance", 0.40, "door_front", side="centre", popular=True)
add_dest("g_sclas_entrance", "SCLAS Entrance", "facility", "G", "SCLAS Entrance", 109.65, "door_front", side="centre")

dest_db = {
    "datasetStatus": "surveyed_measurements_partial",
    "note": "Room and lab IDs, floor counts, user-provided corridor distances, stair and restroom positions are entered from the user's measurements. Room footprints use the supplied 2.23 m x 5 m typical size. This is a corridor-based schematic; several lift and facility offsets were not measured and are shown as approximate. Verify the map on site before relying on turn-by-turn directions.",
    "institution": "SIMATS University", "building": "SCAD Building",
    "categories": categories, "destinations": destinations
}

map_floors, nodes, edges, start_points = [], [], [], []
floor_path_nodes = {}
vertical_groups = {"stairs_scad": [], "stairs_centre": [], "stairs_sclas": [], "lift_single": [], "lift_pair_a": [], "lift_pair_b": []}

def node(id_, floor, x, y, kind, label):
    # Keep the corridor length on the vertical axis so the floor plan reads naturally on a phone.
    nodes.append({"id": id_, "floorId": floor, "x": y, "y": round(max(0.0, min(110.05, x)), 2), "kind": kind, "label": label})

for floor_id, floor_name, level in FLOORS:
    areas = [{"id": floor_id + "_outline", "kind": "outline", "label": "", "x": 0, "y": 0, "w": 17, "h": 110.05, "destinationId": ""},
             {"id": floor_id + "_corridor", "kind": "corridor", "label": "Main corridor · 3.49 m", "x": 6.25, "y": 3.94, "w": 3.49, "h": 102.17, "destinationId": ""}]
    scad_end_id = "G_scad_entrance" if floor_id == "G" else floor_id + "_scad_edge"
    sclas_end_id = "G_sclas_entrance" if floor_id == "G" else floor_id + "_sclas_edge"
    if floor_id != "G":
        node(scad_end_id, floor_id, 0.0, 7.995, "corridor", "SCAD-side corridor end")
        node(sclas_end_id, floor_id, 110.05, 7.995, "corridor", "SCLAS-side corridor end")
    path = [(0.0, "entrance", "SCAD Entrance", scad_end_id), (9.36, "stairs", "SCAD-side stairs", floor_id + "_stair_scad"),
            (27.0, "corridor", "Lift 1 lobby", floor_id + "_corridor_access_lift_single"), (58.15, "stairs", "Centre stairs", floor_id + "_stair_centre"),
            (58.15, "corridor", "Lift 2A lobby", floor_id + "_corridor_access_lift_pair_a"), (60.5, "corridor", "Lift 2B lobby", floor_id + "_corridor_access_lift_pair_b"),
            (93.41, "stairs", "SCLAS-side stairs", floor_id + "_stair_sclas"), (110.05, "entrance", "SCLAS Entrance", sclas_end_id)]
    path[3] = (58.15, "stairs", "Centre stairs", floor_id + "_stair_centre")
    used_area_ids = set()
    for d in [d for d in destinations if d["floorId"] == floor_id]:
        x = 0.0
        if d["id"].startswith("room_"):
            n = int(d["id"].split("_")[-1][-2:])
            x = ROOM_DISTANCE[floor_id][max(0, n - 1)]
            kind, ydoor = "room", 6.25
        elif d["id"].startswith("lab_"):
            n = int(d["id"].split("_")[-1][-2:])
            x = LAB_DISTANCE[floor_id][max(0, n - 1)]
            kind, ydoor = "room", 6.25
        elif "restroom_women" in d["id"]:
            x, kind, ydoor = 17.36, "room", 9.74
        elif "restroom_men" in d["id"]:
            x, kind, ydoor = 87.95, "room", 9.74
        elif d["id"] == "g_scad_pr": x, kind, ydoor = 9.36, "room", 6.25
        elif d["id"] == "g_sclas_pr": x, kind, ydoor = 68.40, "room", 6.25
        elif d["id"].endswith("_staff_room"): x, kind, ydoor = 17.11, "room", 9.74
        elif d["id"] == "g_open_hall": x, kind, ydoor = 4.00, "room", 9.74
        elif d["id"] == "g_scad_entrance": x, kind, ydoor = 0.0, "entrance", 7.995
        elif d["id"] == "g_sclas_entrance": x, kind, ydoor = 110.05, "entrance", 7.995
        elif "stair_scad" in d["id"]: x, kind, ydoor = 9.36, "stairs", 7.995
        elif "stair_centre" in d["id"]: x, kind, ydoor = 58.15, "stairs", 7.995
        elif "stair_sclas" in d["id"]: x, kind, ydoor = 93.41, "stairs", 7.995
        elif "lift_single" in d["id"]: x, kind, ydoor = 27.0, "lift", 7.995
        elif "lift_pair_a" in d["id"]: x, kind, ydoor = 58.15, "lift", 7.995
        elif "lift_pair_b" in d["id"]: x, kind, ydoor = 60.5, "lift", 7.995
        else: continue
        area_id = "area_" + d["id"]
        if area_id not in used_area_ids:
            if d["id"].startswith("room_") or d["id"].startswith("lab_"):
                ax, ay, aw, ah = 1.25, max(0.0, x - 1.115), 5.0, 2.23
            elif kind == "stairs":
                ax, ay, aw, ah = 6.845, max(0.0, x - 2.73), 2.3, 5.46
            elif kind == "lift":
                if "pair" in d["id"]:
                    aw, ah = 2.785, 3.5
                    ax = 10.35 if "pair_a" in d["id"] else 13.135
                else:
                    aw, ah = 3.26, 2.79
                    ax = 10.35
                ay = max(0.0, x - ah / 2)
            else:
                if "restroom_" in d["id"]:
                    ax, ay, aw, ah = 10.35, max(0.0, x - 2.615), 3.07, 5.23
                elif d["id"].endswith("_staff_room"):
                    ax, ay, aw, ah = 13.53, max(0.0, x - 2.52), 3.47, 5.04
                elif d["id"] == "g_scad_pr":
                    # Keep the SCAD PR visible on the left near the matching entrance.
                    ax, ay, aw, ah = 1.25, max(0.0, x - 1.115), 5.0, 2.23
                elif d["id"] == "g_sclas_pr":
                    # The measured PR gap places SCLAS PR beside Lab 005; offset its
                    # schematic footprint just past the lab to keep both labels readable.
                    ax, ay, aw, ah = 1.25, max(0.0, x + 2.10), 5.0, 2.23
                elif d["id"] == "g_open_hall":
                    ax, ay, aw, ah = 8.02, 0.0, 8.98, 9.36
                else:
                    ax, ay, aw, ah = (10.35 if ydoor > 9.0 else 1.25), max(0.0, x - 1.115), 3.2, 2.23
            areas.append({"id": area_id, "kind": kind, "label": d["roomNumber"], "x": round(ax, 2), "y": ay, "w": aw, "h": ah, "destinationId": d["id"]})
            used_area_ids.add(area_id)
        door_y = 6.25 if ydoor < 7.0 else (9.74 if ydoor > 9.0 else 7.995)
        path_y = 7.995
        path_node = f"{floor_id}_corridor_{slug(d['id'])}"
        door_node = d["nodeId"]
        if kind in ("room", "entrance"):
            if kind == "room":
                node(path_node, floor_id, x, path_y, "corridor", d["roomNumber"] + " junction")
            else:
                path_node = door_node
            node(door_node, floor_id, x, door_y, "door" if kind == "room" else "entrance", d["roomNumber"])
            if abs(door_y - path_y) > 0.01:
                edges.append({"a": path_node, "b": door_node, "kind": "walk"})
            path.append((x, "corridor", d["roomNumber"], path_node))
        elif kind == "lift":
            suffix = d["id"][len(floor_id) + 1:]
            access_id = floor_id + "_corridor_access_" + suffix
            lift_cross = 11.98 if suffix == "lift_single" else (11.7425 if suffix == "lift_pair_a" else 14.5275)
            node(access_id, floor_id, x, 7.995, "corridor", d["roomNumber"] + " lobby")
            node(door_node, floor_id, x, lift_cross, "lift", d["roomNumber"])
            edges.append({"a": access_id, "b": door_node, "kind": "walk"})
            path.append((x, "corridor", d["roomNumber"] + " lobby", access_id))
            vertical_groups[suffix].append(door_node)
        else:
            node(door_node, floor_id, x, path_y, kind, d["roomNumber"])
            path.append((x, kind, d["roomNumber"], door_node))
            suffix = d["id"][len(floor_id) + 1:]
            if kind == "stairs":
                vertical_groups[suffix.replace("stair_", "stairs_")].append(door_node)

    # Slide and entrance steps at both ground-floor ends (user specified matching structures).
    if floor_id == "G":
        areas.extend([
            {"id": "g_scad_slide", "kind": "entrance", "label": "SCAD slide · 1.17 m × 4.85 m", "x": 6.25, "y": 0, "w": 1.17, "h": 4.85, "destinationId": "g_scad_entrance"},
            {"id": "g_scad_steps", "kind": "stairs", "label": "Entrance steps · 1.3 m × 1.6 m", "x": 10.4, "y": 0.4, "w": 1.3, "h": 1.6, "destinationId": ""},
            {"id": "g_sclas_slide", "kind": "entrance", "label": "SCLAS slide · 1.17 m × 4.85 m", "x": 6.25, "y": 105.20, "w": 1.17, "h": 4.85, "destinationId": "g_sclas_entrance"},
            {"id": "g_sclas_steps", "kind": "stairs", "label": "Entrance steps · 1.3 m × 1.6 m", "x": 10.4, "y": 108.35, "w": 1.3, "h": 1.6, "destinationId": ""},
            {"id": "g_open_under_scad_stairs", "kind": "room", "label": "Open space", "x": 10.35, "y": 6.63, "w": 2.3, "h": 5.46, "destinationId": ""},
            {"id": "g_open_under_centre_stairs", "kind": "room", "label": "Open space", "x": 1.25, "y": 55.42, "w": 2.3, "h": 5.46, "destinationId": ""},
            {"id": "g_open_under_sclas_stairs", "kind": "room", "label": "Open space", "x": 10.35, "y": 90.68, "w": 2.3, "h": 5.46, "destinationId": ""},
            {"id": "g_open_between_stairs", "kind": "room", "label": "Open space", "x": 13.55, "y": 70.0, "w": 2.22, "h": 4.51, "destinationId": ""},
        ])
    map_floors.append({"id": floor_id, "name": floor_name, "shortName": "G" if floor_id == "G" else str(level),
                       "level": level, "width": 17.0, "height": 110.05, "areas": areas})
    path.sort(key=lambda p: (p[0], p[1]))
    unique_path = []
    seen = set()
    for item in path:
        if item[3] in seen: continue
        seen.add(item[3]); unique_path.append(item)
    floor_path_nodes[floor_id] = unique_path
    for i, item in enumerate(unique_path):
        if i:
            edges.append({"a": unique_path[i - 1][3], "b": item[3], "kind": "walk"})

    # Main ground entrances and every-floor stair/lift lobby can be chosen as a manual start.
    if floor_id == "G":
        start_points.extend([
            {"id": "start_scad_entrance", "label": "SCAD Entrance · Ground Floor", "nodeId": "G_scad_entrance", "isDefault": True},
            {"id": "start_sclas_entrance", "label": "SCLAS Entrance · Ground Floor", "nodeId": "G_sclas_entrance", "isDefault": False},
        ])
    for prefix, label, x in STAIR_X:
        start_points.append({"id": f"start_{floor_id}_{prefix}_stairs", "label": f"{label} · {floor_name}", "nodeId": f"{floor_id}_stair_{prefix}", "isDefault": False})
    for prefix, label, x in LIFT_X:
        start_points.append({"id": f"start_{floor_id}_{prefix}_lift", "label": f"{label} · {floor_name}", "nodeId": f"{floor_id}_lift_{prefix}", "isDefault": False})

for group, ids in vertical_groups.items():
    for a, b in zip(ids, ids[1:]):
        edges.append({"a": a, "b": b, "kind": "stairs" if group.startswith("stairs") else "lift"})

map_db = {
    "datasetStatus": "surveyed_measurements_partial",
    "note": dest_db["note"], "building": "SCAD Building", "units": "metres",
    "floorHeight": 4.0, "stairsCostPerFloor": 14.0, "liftCostPerFloor": 6.0,
    "liftWaitCost": 20.0, "walkingSpeed": 1.2,
    "floors": map_floors, "nodes": nodes, "edges": edges, "startPoints": start_points,
}

schedule = {
    "profiles": ["Mike", "Eleven", "Hopper", "Dustin", "Will", "Steve", "Robin", "Nancy", "Max", "Jonathan"],
    "defaultProfile": "Mike", "recurrence": "Monday-Friday weekly", "durationMonths": 3,
    "note": "Mike's timetable supplied by the user. Dustin's timetable can be added when provided.",
    "entries": [
        {"profile": "Mike", "start": "08:00", "end": "09:00", "subject": "App Development", "destinationId": "lab_003", "kind": "class"},
        {"profile": "Mike", "start": "09:15", "end": "10:15", "subject": "AI", "destinationId": "room_504", "kind": "class"},
        {"profile": "Mike", "start": "10:15", "end": "10:45", "subject": "Break", "destinationId": "", "kind": "break"},
        {"profile": "Mike", "start": "10:45", "end": "11:45", "subject": "Full Stack Development", "destinationId": "lab_301", "kind": "class"},
        {"profile": "Mike", "start": "12:00", "end": "13:00", "subject": "EVS", "destinationId": "room_402", "kind": "class"},
        {"profile": "Mike", "start": "13:00", "end": "14:00", "subject": "Lunch", "destinationId": "", "kind": "break"},
        {"profile": "Mike", "start": "14:00", "end": "15:00", "subject": "Augmented Reality and Virtual Reality", "destinationId": "room_206", "kind": "class"},
    ]
}

(DATA / "scad_destinations.json").write_text(json.dumps(dest_db, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
(DATA / "scad_map.json").write_text(json.dumps(map_db, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
(DATA / "scad_schedule.json").write_text(json.dumps(schedule, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
