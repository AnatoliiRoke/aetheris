import { ApiError, type HttpClient } from './http';
import { camelize } from './planetApi';

/**
 * The status of the answer of the server for a thing it does not know.
 */
const notFoundStatus = 404;

/**
 * A hull of the catalog of the ships (task 00038).
 */
export interface ShipHull {
  id: number;
  code: string;
  nameKey: string;
  descriptionKey: string;
  imageKey: string | null;
  partGroupCode: string;
  /** The group of the hull. */
  partGroupId?: number;
  /** The localisation key of the name of the group of the hull: the class of the hull. */
  partGroupNameKey: string;
  /** The role of the hull: what it carries. */
  role: string;
  /** How many slots the hull has. */
  slots: number;
  /** How much the hold of the hull takes. */
  holdCapacity: number;
  /** How strong the hull is. */
  integrity: number;
  /** The weight of the hull in tonnes. */
  weight: number;
  /** How many extra slots the race gives the hull. */
  raceBonusSlots: number;
  /** How many people the hull needs. The seed sets this to the number of slots. */
  crew: number;
  /** How visible the hull is. A smaller number is harder to detect. */
  signature?: number;
  /** How far a drone may fly from this hull, in field units. Zero when the hull launches none. */
  leashRadius?: number;
}

/**
 * One characteristic of a module that the plaque of a project adds up.
 */
export interface ShipModuleFact {
  /** The kind of the characteristic. */
  kind: string;
  /** The localisation key of the name of the characteristic. */
  nameKey: string;
  /** The localisation key of the unit, or `null`. */
  unitKey: string | null;
  /** The amount the module adds. */
  amount: number;
  /** The order of the characteristic in the lists. */
  sortOrder: number;
}

/**
 * One summed characteristic of the fitted modules.
 */
export interface ShipDesignFact {
  /** The kind of the characteristic. */
  kind: string;
  /** The localisation key of the name of the characteristic. */
  nameKey: string;
  /** The localisation key of the unit, or `null`. */
  unitKey: string | null;
  /** The amount the fitted modules add together. */
  amount: number;
}

/**
 * A module of the catalog of the ships (task 00038).
 */
export interface ShipModule {
  id: number;
  code: string;
  nameKey: string;
  descriptionKey: string;
  imageKey: string | null;
  /** The neutral code of the group of the module: its type. */
  partGroupCode: string;
  /** The localisation key of the name of the group of the module: its type. */
  partGroupNameKey: string;
  /** The role of the module: what it may be put on. */
  role: string;
  /** The kind of the component the module is: the drive, the reactor or the life support. */
  component: string | null;
  /** The hulls the module fits. */
  compatibleHullIds: number[];
  /** The races the module belongs to. */
  raceIds: number[];
  /** How much energy the module takes. */
  energyUse: number;
  /** How much power the module gives, for a reactor. */
  power: number;
  /** How many people the module needs. */
  crew: number;
  /** The push the module gives, for a drive. */
  drivePush: number;
  /** The damage the module makes, for a weapon. */
  damage: number;
  /** The kind of the damage the module makes: the energy or the kinetic one. */
  damageKind: string | null;
  /** The capacity of the shield of the module, for a shield. */
  shieldCapacity: number;
  /** How much cargo the module adds to the hold, in tonnes. */
  cargoCapacity?: number;
  /** How much integrity the armor of the module adds. */
  armor?: number;
  /** How fast the shield of the module recovers. */
  shieldRegen?: number;
  /** How many shield units the module restores over time. */
  shieldRestore?: number;
  /** How many shots the weapon makes in one round. */
  rate?: number;
  /** The size of the launcher, or zero when the weapon has none. */
  launcherSize?: number;
  /** The ammunition the weapon fires. A weapon that fires ammunition has no damage of its own. */
  ammunitionIds?: number[];
  /** The kinds of the places the module takes from (task 00055); a module that takes from none is not a module of extraction. */
  extractionPlaceKinds?: string[];
  /** The order of a flight plan the module opens for a fleet: `hyperfly`, `jump` or `scan`; absent for a module that opens none (task 00058). */
  flightOrder?: string | null;
  /** The class of a drive (task 00072): `normal`, `gravity`, `hyper` or `jump`; absent for a module that is not a drive. */
  engineKind?: string | null;
  /** Accuracy of a weapon against a target group, keyed by the group id. Absent when the module is not a weapon. */
  accuracy?: Record<string, number> | null;
  /** How much damage the module itself can take. */
  integrity?: number;
  /** The share of the hull signature a camouflage module removes, from 0 to 1. */
  signatureCut?: number;
  /** The shutdown order of the group. A smaller number turns off later. Absent when the group has none. */
  defaultPowerPriority?: number | null;
  /** The type of target detected by a scanner. */
  scanTarget?: string | null;
  /** The characteristics the plaque adds up. */
  facts?: ShipModuleFact[];
  /** The weight of one module in tonnes. */
  weight: number;
  /** The marks of the module that the catalog holds. */
  markLevels: number[];
  /** Whether the module is ammunition of a weapon: it is loaded, not fitted. */
  isAmmunition: boolean;
  /** Whether the module is a capsule of inhabitants: it is used on a body, not fitted. */
  isCapsule: boolean;
  /**
   * Whether the module is only a cargo (task 00073): it is never fitted to a hull and is carried
   * in the hold of a ship.
   */
  cargoOnly?: boolean;
  /** The order of a flight plan the cargo opens, `colonize` for the colony module (task 00073). */
  cargoOrder?: string | null;
  /** How fast the drone flies, in field units per second. Zero for a module that is not a drone (task 00071). */
  droneSpeed?: number;
}

/**
 * One round of ammunition a kinetic weapon may fire. It is not a module of a ship.
 */
export interface ShipAmmunition {
  id: number;
  /** The damage of one round. */
  damage: number;
  /** The kind of the damage: the energy or the kinetic one. */
  damageKind: string | null;
  /** The size of the launcher the round fits, or zero when it has none. */
  launcherSize: number;
}

/**
 * The catalog of the ships for the constructor (task 00038).
 */
export interface ShipCatalog {
  hulls: ShipHull[];
  modules: ShipModule[];
  /** The types of the modules, for the filters of the picker. */
  moduleGroups: ShipModuleGroup[];
  /** How many projects the player may keep. */
  designLimit: number;
  /** How many projects the player has. */
  designCount: number;
  /** The ammunition a kinetic weapon may fire. */
  ammunition?: ShipAmmunition[];
}

/**
 * A type of a module: the group of the module, with the name of the group and how many modules
 * of it the catalog holds (task 00038).
 */
export interface ShipModuleGroup {
  /** The neutral code of the group. */
  code: string;
  /** The localisation key of the name of the group. */
  nameKey: string;
  /** How many modules of the group the catalog holds. */
  count: number;
}

/**
 * A slot of a project of a ship (task 00038).
 */
export interface ShipDesignSlot {
  slotIndex: number;
  partTypeId: number;
  markLevel: number;
  hasRaceBonus: boolean;
  /** The shutdown order of the slot. A smaller number turns off later. */
  powerPriority?: number | null;
}

/**
 * What a project of a ship gives (task 00038).
 */
export interface ShipDesignSummary {
  totalSlots: number;
  usedSlots: number;
  freeSlots: number;
  weight: number;
  energyUse: number;
  energyPower: number;
  crew: number;
  holdCapacity: number;
  integrity: number;
  /** The push the drives of the ship give. */
  drivePush: number;
  /** The energy damage the weapons of the ship make in one round. */
  energyDamage: number;
  /** The greatest kinetic damage the weapons make in one round. */
  kineticDamage: number;
  /** The capacity of the shields of the ship. */
  shieldCapacity: number;
  hasDrive: boolean;
  hasReactor: boolean;
  /** How much integrity the fitted armor adds. */
  armor?: number;
  /** How fast the shields recover, with the shield restorers. */
  shieldRegen?: number;
  /** The least kinetic damage the weapons make in one round. */
  kineticDamageMin?: number;
  /** The greatest kinetic damage the weapons make in one round. */
  kineticDamageMax?: number;
  /** The least damage all the weapons make in one round, as the server counts it. */
  damageMin?: number;
  /** The greatest damage all the weapons make in one round. */
  damageMax?: number;
  /** The characteristics of the fitted modules that the plaque adds up. */
  facts?: ShipDesignFact[];
}

/**
 * A project of a ship (task 00038).
 */
export interface ShipDesign {
  id: number;
  name: string;
  planetId: number;
  hullPartTypeId: number;
  hasRaceBonusSlot: boolean;
  isArchived: boolean;
  createdAt: string;
  updatedAt: string;
  version: number;
  slots: ShipDesignSlot[];
  summary: ShipDesignSummary;
  /** Whether a finished ship of this project exists. The project then cannot be edited or archived. */
  hasBuiltShips?: boolean;
  /** The problems of the project that do not stop it from being saved or built (task 00072). */
  warnings?: ShipDesignWarning[];
}

/**
 * A problem of a project that does not stop it (task 00072): the code and the slots it names.
 */
export interface ShipDesignWarning {
  code: string;
  slotIndexes: number[];
}

/**
 * A slot as the client sends it (task 00038).
 */
export interface ShipDesignSlotInput {
  slotIndex: number;
  partTypeId: number;
  markLevel: number;
  hasRaceBonus: boolean;
  /** The shutdown order of the slot. `null` asks the server for the order of the group. */
  powerPriority?: number | null;
}

/**
 * The endpoints of the fleet module over HTTP.
 */
export interface FleetApi {
  /** The catalog of the ships of the constructor. */
  shipCatalog(planetId: number): Promise<ShipCatalog>;
  /** The projects of the player. */
  designs(planetId?: number, includeArchived?: boolean): Promise<ShipDesign[]>;
  /** One project of the player. */
  design(designId: number): Promise<ShipDesign>;
  /** Creates a project of a ship. */
  createDesign(request: { planetId: number; name: string; hullPartTypeId: number; hasRaceBonusSlot: boolean }): Promise<ShipDesign>;
  /** Renames a project of a ship. */
  renameDesign(designId: number, name: string): Promise<ShipDesign>;
  /** Saves the hull and the slots of a project of a ship. */
  saveDesign(request: {
    designId: number;
    hullPartTypeId: number;
    hasRaceBonusSlot: boolean;
    slots: ShipDesignSlotInput[];
  }): Promise<ShipDesign>;
  /** Archives a project of a ship. */
  archiveDesign(designId: number): Promise<ShipDesign>;
  /** The shipyard of a body: the queue, the projects and the finished ships (task 00039). */
  shipyard(planetId: number): Promise<ShipyardView>;
  /** Puts a project into the shipyard queue of a body. */
  enqueueShipyard(request: { planetId: number; planetBuildingId?: number | null; designId: number; quantity: number }): Promise<ShipyardView>;
  /** Cancels a record of a shipyard queue and returns what it paid. */
  cancelShipyard(orderId: number): Promise<ShipyardView>;
  /** The finished ships of a body. */
  ships(planetId: number): Promise<FinishedShip[]>;
  /** Takes a finished ship apart on the shipyard of its body. */
  disassembleShip(shipId: number): Promise<ShipyardView>;
  /** Puts the repair of a damaged ship into the shipyard queue of its body (task 00066). */
  repairShip(shipId: number, planetBuildingId: number | null): Promise<ShipyardView>;
  /** The fleets of the player and the ships that are in no fleet (task 00040). */
  fleets(): Promise<FleetsView>;
  /** The fleets of the player that are under way, as the map draws them (task 00059). */
  fleetsInFlight(): Promise<FleetsInFlight>;
  /** Forms a fleet of free ships that stand on one body; the body is the home of the fleet. */
  createFleet(request: { planetId: number; name: string; shipIds: number[] }): Promise<FleetsView>;
  /** Puts free ships into a fleet. */
  addFleetShips(request: { fleetId: number; shipIds: number[] }): Promise<FleetsView>;
  /** Takes ships out of a fleet; they stay on the body as free ships. */
  removeFleetShips(request: { fleetId: number; shipIds: number[] }): Promise<FleetsView>;
  /** Moves ships to another fleet that stands on the same body. */
  transferFleetShips(request: { fleetId: number; targetFleetId: number; shipIds: number[] }): Promise<FleetsView>;
  /** Renames a fleet. */
  renameFleet(request: { fleetId: number; name: string }): Promise<FleetsView>;
  /** Disbands a fleet; its ships stay on the body as free ships. */
  dissolveFleet(fleetId: number): Promise<FleetsView>;
  /** The flight plans of the player (task 00050). */
  flightPlans(): Promise<FlightPlan[]>;
  /** Writes a flight plan for a fleet; the fleet has none yet. `intercept` holds the stance (task 00064). */
  createFlightPlan(request: { fleetId: number; orders: FlightPlanOrderInput[]; intercept?: boolean }): Promise<FlightPlan>;
  /** Changes the orders of the flight plan of a fleet. `intercept` holds the stance (task 00064). */
  saveFlightPlan(request: { fleetId: number; orders: FlightPlanOrderInput[]; intercept?: boolean }): Promise<FlightPlan>;
  /** Deletes the flight plan of a fleet. */
  deleteFlightPlan(fleetId: number): Promise<void>;
  /** Stops the flight plan of a fleet: the fleet waits where it is. */
  stopFlightPlan(fleetId: number): Promise<FlightPlan>;
  /** Puts the flight plan of a fleet under way. */
  executeFlightPlan(fleetId: number): Promise<FlightPlan>;
  /**
   * Writes the plan of a colonization for a fleet (task 00073, the button «Колонізувати» of the map): the flight to
   * the planet, spread over its commands as the fleet can fly it, and the colonization; the plan is a draft.
   */
  colonizeFlightPlan(request: { fleetId: number; planetId: number }): Promise<FlightPlan>;
  /** The distance and the time of a flight, counted by the server (task 00053); `null` when the place is unknown. */
  flightEstimate(request: FlightEstimateRequest): Promise<FlightEstimate | null>;
  /** The fuel of the route of the plan of a fleet and what the hold holds (task 00072). */
  fuelEstimate(fleetId: number): Promise<FlightFuelEstimate | null>;
  /**
   * What the window of a plan shows under its orders, counted by the server in one request for the whole plan:
   * the time of every flight and what the holds are foreseen to carry after every order of extraction.
   */
  draftEstimate(fleetId: number, orders: FlightPlanOrderInput[]): Promise<FlightPlanDraftEstimate>;
  /** What the holds of the ships of a fleet carry (task 00056); read when the window of the hold opens. */
  fleetHold(fleetId: number): Promise<FleetHold>;
  /** Reads the battle formations of a fleet with the limits and the references a squadron may name (task 00071). */
  battleFormations(fleetId: number): Promise<BattleFormationsView>;
  /** Writes the whole content of a battle formation; a stale version is refused (task 00071). */
  saveBattleFormation(request: SaveBattleFormationRequest): Promise<BattleFormationsView>;
  /** Makes a battle formation, empty or as a copy of one formation of the same fleet (task 00071). */
  createBattleFormation(request: { fleetId: number; name: string; copyFromFormationId?: number }): Promise<BattleFormationsView>;
  /** Copies a formation of another fleet of the player into a fleet (task 00071). */
  copyBattleFormation(request: {
    fleetId: number;
    sourceFleetId: number;
    sourceFormationId: number;
    name: string;
  }): Promise<BattleFormationsView>;
  /** Deletes a battle formation that is not the default one (task 00071). */
  deleteBattleFormation(request: { fleetId: number; formationId: number }): Promise<BattleFormationsView>;
  /** Makes a battle formation the default one of its fleet (task 00071). */
  setDefaultBattleFormation(request: { fleetId: number; formationId: number }): Promise<BattleFormationsView>;
  /**
   * Loads the resources and the modules of the body into the holds of the fleet (task 00073).
   */
  cargoLoad(request: FleetCargoRequest): Promise<FleetHold>;
  /**
   * Puts the resources and the modules of the hold of the fleet back onto the body it stands on
   * (task 00073).
   */
  cargoUnload(request: FleetCargoRequest): Promise<FleetHold>;
}

/**
 * One thing a command of a load or an unload carries (task 00073).
 */
export interface FleetCargoItem {
  /** What it is: `resource` or `part`. */
  kind: 'resource' | 'part';
  /** The resource or the kind of the module. */
  id: number;
  /** The mark level of a module; one for a resource. */
  markLevel: number;
  /** Whether a module carries the bonus of its race. */
  hasRaceBonus: boolean;
  /** How much of the resource, or how many modules. */
  amount: number;
}

/**
 * What a command of a load or an unload carries (task 00073).
 */
export interface FleetCargoRequest {
  /** The fleet whose hold is changed. */
  fleetId: number;
  /** What to carry. */
  items: FleetCargoItem[];
}

/**
 * Writes one thing of a load or an unload as the server reads it (task 00073).
 *
 * @param item The thing.
 * @returns The payload.
 */
function cargoItemPayload(item: FleetCargoItem): Record<string, unknown> {
  return item.kind === 'resource'
    ? { kind: item.kind, id: item.id, amount: item.amount }
    : { kind: item.kind, id: item.id, mark_level: item.markLevel, has_race_bonus: item.hasRaceBonus, amount: item.amount };
}

/**
 * A flight plan of a fleet with its orders (task 00050).
 */
export interface FlightPlan {
  id: number;
  /** The fleet the plan is made for. */
  fleetId: number;
  /** The state of the plan: the client turns the code into a word. */
  stateCode: string;
  createdAt: string;
  updatedAt: string;
  version: number;
  orders: FlightPlanOrder[];
  /** The position of the order the fleet carries out now; zero before the plan begins (task 00053). */
  currentPosition?: number;
  /** Why the plan stopped by itself: the code of a refusal of the server, or `null` (task 00053). */
  pauseCode?: string | null;
  /** Whether the fleet intercepts an enemy that comes into detection range (task 00064). */
  intercept?: boolean;
}

/**
 * An order of a flight plan (task 00050).
 */
export interface FlightPlanOrder {
  id: number;
  /** The position of the order in the plan, from one. */
  position: number;
  /** The type of the order: `fly`, `attack`, `mine`, `scan`, `load`, `unload`, `wait` or `return`. */
  typeCode: string;
  /** The kind of the target: `none`, `system`, `object`, `point` or `planet`. */
  targetKind: string;
  targetSectorId: number;
  targetSystemId: number;
  targetObjectId: number;
  targetX: number;
  targetY: number;
  targetZ: number;
  durationSeconds: number;
  /** The parameters of the order as a document. */
  parameters: string;
  /**
   * The key that binds the legs of one command of the player together (task 00072): the legs of a
   * hyperflight or of a jump share one key, so the client shows them as one row with a list under
   * it. It is `null` for an order that stands alone.
   */
  groupKey?: string | null;
  /** The command of the player the legs come from (task 00072): `hyperfly` or `jump`. */
  command?: string | null;
  /** The role of the order in the group (task 00072): `normal`, `to_edge`, `ftl` or `from_edge`. */
  leg?: string | null;
}

/**
 * The fuel of the route of a plan and what the hold of the fleet holds (task 00072).
 */
export interface FlightFuelEstimate {
  /** The legs of the route, one after another. */
  legs: FlightFuelLeg[];
  /** The legs of the flight home, when the check of the fuel counts it. */
  returnLegs: FlightFuelLeg[];
  /** The need of every resource, with what the hold holds now. */
  fuelNeed: FlightFuelResource[];
  /** The resources the fleet does not have enough of. */
  shortages: FlightFuelShortage[];
}

/**
 * One leg of a route and what it burns (task 00072).
 */
export interface FlightFuelLeg {
  /** The role of the leg: `normal`, `to_edge`, `ftl` or `from_edge`. */
  leg: string;
  /** The class of the drives the leg uses: `normal`, `hyper` or `jump`. */
  kind: string;
  fromSectorId: number;
  fromSystemId?: number | null;
  fromOrbit?: number | null;
  toSectorId: number;
  toSystemId?: number | null;
  toOrbit?: number | null;
  /** The distance of the leg, in the units of the map. */
  distance: number;
  /** How long the leg lasts, in game seconds. */
  seconds: number;
  /** The fuel the leg burns, by the resource. */
  fuel: FlightFuelResource[];
}

/**
 * One resource of the fuel of a leg (task 00072).
 */
export interface FlightFuelResource {
  /** The resource. */
  resourceTypeId: number;
  /** How much of the resource the leg burns, or how much the route needs. */
  amount: number;
  /** How much of the resource the hold of the fleet holds now. */
  have: number;
}

/**
 * One resource the fleet does not have enough of (task 00072).
 */
export interface FlightFuelShortage {
  /** The resource. */
  resourceTypeId: number;
  /** How much of the resource the route needs. */
  need: number;
  /** How much of the resource the hold of the fleet holds now. */
  have: number;
}

/**
 * What the window of a plan shows under its orders, counted by the server in one request.
 */
export interface FlightPlanDraftEstimate {
  /** The time of every flight of the plan; an order that is not a flight or names no place is not listed. */
  times: OrderTimeEstimate[];
  /** What the holds carry after every order of extraction of the plan. */
  mines: MineOrderEstimate[];
}

/**
 * The time of one flight of a plan, in game seconds.
 */
export interface OrderTimeEstimate {
  /** The position of the order in the plan, from one. */
  position: number;
  emptySeconds: number;
  currentSeconds: number;
  fullSeconds: number;
  /** Whether every ship of the fleet has the drives the flight needs. */
  canFly: boolean;
}

/**
 * The forecast of one order of extraction of a plan.
 */
export interface MineOrderEstimate {
  /** The position of the order in the plan, from one. */
  position: number;
  /** The units of all the resources the holds carry when the order is over. */
  resourcesInHold: number;
  /** The units the orders of extraction of the plan took up to this one, this one included. */
  mined: number;
  /** Whether the holds are full when the order is over. */
  holdFull: boolean;
  /** Why the order takes nothing: `no_module`, `nothing_here` or `place_unknown`; `null` otherwise. */
  noteCode: string | null;
}

/**
 * An order of a flight plan as the client sends it (task 00050).
 */
export interface FlightPlanOrderInput {
  typeCode: string;
  targetKind: string;
  targetSectorId: number;
  targetSystemId: number;
  targetObjectId: number;
  targetX: number;
  targetY: number;
  targetZ: number;
  durationSeconds: number;
  parameters: string;
}

/**
 * A finished ship as the fleets show it (task 00040).
 */
export interface FleetShip {
  id: number;
  /** The body the ship stands on. */
  planetId: number;
  designId: number;
  /** The name of the project the ship was built from. */
  name: string;
  /** The localisation key of the name of the hull. */
  hullNameKey: string;
  /** The localisation key of the class of the hull. */
  classNameKey: string;
  /** The worst condition of the parts of the ship, in per cent. */
  conditionPercent: number;
  crew: number;
  upkeepPerHour: number;
  /** The fleet the ship is in, or `null` when it is free. */
  fleetId: number | null;
}

/**
 * A fleet with its ships (task 00040).
 */
export interface Fleet {
  id: number;
  name: string;
  /** The home body of the fleet: its base. */
  homePlanetId: number;
  /** The body whose orbit the fleet stands on now. */
  planetId: number;
  sectorId: number;
  /** The state of the fleet; the client turns the code into a word. */
  stateCode: string;
  crew: number;
  upkeepPerHour: number;
  createdAt: string;
  ships: FleetShip[];
  /** The hold of all the ships, as the projects of the ships give it. */
  holdCapacity: number;
  /** The integrity of all the ships. */
  integrity: number;
  /** The least damage all the weapons make in one round. */
  damageMin: number;
  /** The greatest damage all the weapons make in one round. */
  damageMax: number;
  /** The capacity of all the shields. */
  shieldCapacity: number;
  /** The object of the map the fleet stands at; `null` in open space or before its first flight (task 00053). */
  objectId?: number | null;
  /** The star system the fleet stands in; `null` in open space (task 00053). */
  systemId?: number | null;
  /** The first axis of the position of the fleet in the galaxy; `null` before its first flight (task 00053). */
  positionX?: number | null;
  /** The second axis of the position of the fleet in the galaxy (task 00053). */
  positionY?: number | null;
  /** The third axis of the position of the fleet in the galaxy (task 00053). */
  positionZ?: number | null;
  /** The flight of the fleet when it is under way, or `null` (task 00053). */
  flight?: FleetFlight | null;
}

/**
 * The flight of a fleet that is under way (task 00053): where it goes and when it arrives.
 */
export interface FleetFlight {
  /** The order of the plan that is the flight. */
  orderId: number;
  /** The moment of game time the fleet left. */
  startedAt: string;
  /** The moment of game time the fleet arrives. */
  arrivesAt: string;
  /** The distance of the flight, in light-years. */
  distance: number;
  /** The speed of the fleet, in light-years per hour. */
  speed: number;
  /** The sector the fleet left (task 00059). */
  fromSectorId: number;
  /** The system the fleet left, or `null` in open space (task 00059). */
  fromSystemId: number | null;
  /** The orbit the fleet left, or `null` outside a system (task 00059). */
  fromOrbit: number | null;
  /** The first axis of the place the fleet left. */
  fromX: number;
  /** The second axis of the place the fleet left. */
  fromY: number;
  /** The third axis of the place the fleet left. */
  fromZ: number;
  toSectorId: number;
  toSystemId: number | null;
  toObjectId: number | null;
  toPlanetId: number | null;
  /** The orbit of the destination, or `null` outside a system (task 00059). */
  toOrbit: number | null;
  toX: number;
  toY: number;
  toZ: number;
  /** The class of the drives of the flight (task 00072): `normal`, `hyper` or `jump`. */
  legKind?: string;
  /** The moment of game time the preparation of a jump is over, or `null` for a flight that is not a jump (task 00072). */
  prepEndsAt?: string | null;
}

/**
 * The fleets of the player that are under way, as the map of the galaxy draws them (task 00059).
 */
export interface FleetsInFlight {
  /** The fleets that are under way, the oldest flight first. */
  fleets: FleetInFlight[];
  /** The fleets that stand at a place, so the map shows a fleet that arrived (task 00059). */
  stationed?: FleetStationed[];
  /** The game time of the answer, so the client counts the time left of a flight. */
  gameNow?: string;
  /** How many game seconds pass in a real second. */
  timeMultiplier?: number;
  /** Foreign fleets the player sees that are under way (task 00064). */
  visibleFleets?: FleetInFlight[];
  /** Foreign fleets the player sees that stand (task 00064). */
  visibleStationed?: FleetStationed[];
}

/**
 * One fleet of the player that stands at a place (task 00059).
 */
export interface FleetStationed {
  /** The fleet. */
  fleetId: number;
  /** The name of the fleet. */
  name: string;
  /** The sector the fleet stands in. */
  sectorId: number;
  /** The star system the fleet stands in, or `null` in open space. */
  systemId: number | null;
  /** The orbit the fleet stands on, or `null` outside a system. */
  orbit: number | null;
  /** The first axis of the place of the fleet in the galaxy. */
  x: number;
  /** The second axis of the place of the fleet in the galaxy. */
  y: number;
  /** The third axis of the place of the fleet in the galaxy. */
  z: number;
  /** The active battle of the fleet, or absent (task 00064). */
  battleId?: number | null;
  /** The owner of a foreign fleet (task 00064). */
  ownerPlayerId?: string | null;
}

/**
 * One fleet of the player that is under way (task 00059).
 */
export interface FleetInFlight {
  /** The fleet. */
  fleetId: number;
  /** The name of the fleet. */
  name: string;
  /** The flight of the fleet: where it left, where it goes and when it arrives. */
  flight: FleetFlight;
  /** The place of the sector the fleet left, in the axes of the galaxy, or `null` when the sector is gone. */
  fromSector: FleetSectorPlace | null;
  /** The place of the sector the fleet flies to, in the axes of the galaxy, or `null` when the sector is gone. */
  toSector: FleetSectorPlace | null;
  /** The active battle of the fleet, or absent (task 00064). */
  battleId?: number | null;
  /** The owner of a foreign fleet (task 00064). */
  ownerPlayerId?: string | null;
}

/**
 * The place of a sector of the map (task 00059): the axes of the galaxy.
 */
export interface FleetSectorPlace {
  /** The sector. */
  sectorId: number;
  /** The first axis of the sector in the galaxy. */
  x: number;
  /** The second axis of the sector in the galaxy. */
  y: number;
  /** The third axis of the sector in the galaxy. */
  z: number;
}

/**
 * What a flight of a fleet to a place takes, as the server counts it (task 00053).
 */
export interface FlightEstimate {
  /** The distance of the flight, in light-years. */
  distance: number;
  /** The speed of the fleet with an empty hold, in light-years per hour. */
  emptySpeed: number;
  /** The speed of the fleet with the cargo it carries now. */
  currentSpeed: number;
  /** The speed of the fleet with a full hold. */
  fullSpeed: number;
  /** The time with an empty hold, in game seconds. */
  emptySeconds: number;
  /** The time with the cargo the fleet carries now, in game seconds. */
  currentSeconds: number;
  /** The time with a full hold, in game seconds. */
  fullSeconds: number;
  /** Whether the fleet can fly at all: every ship of it has a drive. */
  canFly: boolean;
}

/**
 * What the holds of the ships of a fleet carry (task 00056).
 */
export interface FleetHold {
  fleetId: number;
  /** The room of all the holds of the fleet, in tonnes. */
  capacity: number;
  /** What the holds carry now, in tonnes. */
  carried: number;
  /** What is in the holds; an item with nothing in it is not listed. */
  items: FleetHoldItem[];
  /** The modules in the holds, the greatest number first (task 00057). */
  parts?: FleetHoldPart[];
  /**
   * The orders of a flight plan the fleet may be given, because of the modules it carries
   * (task 00073): `colonize` for a fleet with a colony module in its hold.
   */
  availableOrders?: string[];
  /** How many bodies the player has, the home body among them (task 00073). */
  ownedPlanets?: number;
  /** How many bodies the player may have at once (task 00073). */
  planetLimit?: number;
  /**
   * The weight of one unit of every resource, in tonnes, as the data of the resource says, so the window
   * counts the room of a load in the same tonnes as the capacity and the load of the holds.
   */
  resourceWeights?: { resourceId: number; weight: number }[];
}

/**
 * The wanted share of the common stock of the hold that goes to a squadron (task 00071).
 */
export interface BattleHoldShare {
  /** `drone` or `ammo`. */
  kind: string;
  partTypeId: number;
  /** From zero to one. */
  share: number;
}

/**
 * A squadron of a battle formation (task 00071).
 */
export interface BattleSquadron {
  id: number;
  name: string;
  behaviorCode: string;
  targetRuleCode: string;
  /** The share of the width of the deployment zone, from zero to one. */
  deployX: number;
  /** The share of the depth of the deployment zone, from zero to one. Zero is the own edge. */
  deployY: number;
  shipIds: number[];
  holdShares: BattleHoldShare[];
}

/**
 * A battle formation of a fleet (task 00071).
 */
export interface BattleFormation {
  id: number;
  name: string;
  isDefault: boolean;
  /** The version a save must quote. */
  version: number;
  squadrons: BattleSquadron[];
}

/**
 * A behavior or a rule of the targets a squadron may have (task 00071).
 */
export interface BattleReferenceItem {
  code: string;
  nameKey: string;
}

/**
 * The battle formations of a fleet with the limits of the settings (task 00071).
 */
export interface BattleFormationsView {
  fleetId: number;
  formationMax: number;
  squadronMax: number;
  formations: BattleFormation[];
  behaviors: BattleReferenceItem[];
  targetRules: BattleReferenceItem[];
}

/**
 * What a save writes into a formation (task 00071).
 */
export interface SaveBattleFormationRequest {
  fleetId: number;
  formationId: number;
  expectedVersion: number;
  name: string;
  squadrons: Omit<BattleSquadron, 'id'>[];
}

/**
 * One kind of module in the holds of a fleet (task 00057).
 */
export interface FleetHoldPart {
  partTypeId: number;
  markLevel: number;
  hasRaceBonus: boolean;
  /** How many modules of the kind the fleet carries. */
  quantity: number;
}

/**
 * One kind of resource in the holds of a fleet (task 00056).
 */
export interface FleetHoldItem {
  resourceId: number;
  /** How much of the resource the fleet carries, in tonnes. */
  amount: number;
}

/**
 * What the screen asks the server for to count the time of a flight (task 00053).
 */
export interface FlightEstimateRequest {
  fleetId: number;
  /** `fly` for a flight to a named place, `return` for the flight to the home body of the fleet. */
  typeCode: string;
  /** The place the flight goes to; absent for the return. */
  target?: FlightEstimateTarget;
  /** The place the flight starts at; absent for the place the fleet is at. */
  from?: FlightEstimateTarget;
}

/**
 * A place the estimate of a flight names (task 00053).
 */
export interface FlightEstimateTarget {
  /** The system of the target, when the target is the edge of a system (task 00072). */
  systemId?: number;
  /** The kind of the place: `point`, `planet` or `object`. */
  kind: string;
  sectorId: number;
  objectId: number;
  /** The three axes of a point, inside its sector. */
  x: number;
  y: number;
  z: number;
}

/**
 * The fleets of the player (task 00040).
 */
export interface FleetsView {
  /** How many fleets the spaceports of the player allow. */
  limit: number;
  /** How many fleets the player has. */
  used: number;
  /** Whether the civilization has credits: without them a fleet does not fly. */
  hasCredits: boolean;
  upkeepPerHour: number;
  fleets: Fleet[];
  /** The finished ships that are in no fleet. */
  freeShips: FleetShip[];
  /** The game time of the answer (task 00053). */
  gameNow?: string;
  /** How many game seconds pass in a real second (task 00053). */
  timeMultiplier?: number;
}

/**
 * A resource of an assembly.
 */
export interface ShipyardCost {
  resourceTypeId: number;
  amount: number;
  nameKey: string | null;
  /** How much the player has. Absent on a paid queue record. */
  available?: number | null;
}

/**
 * A stack of parts an assembly takes, or a stack on a finished ship.
 */
export interface ShipyardPart {
  partTypeId: number;
  nameKey: string;
  markLevel: number;
  hasRaceBonus: boolean;
  quantity: number;
  available: number;
  isHull: boolean;
}

/**
 * A record of a shipyard queue.
 */
export interface ShipyardOrder {
  id: number;
  designId: number;
  title: string;
  position: number;
  underWay: boolean;
  finishesAt: string | null;
  durationSeconds: number;
  costs: ShipyardCost[];
  /** How many ships the record assembles. */
  quantity: number;
  /** How many ships of the record are already finished. */
  producedQuantity: number;
  /** The kind of the record: `build` or `repair` (task 00066). */
  kind?: string;
  /** The ship a repair record repairs, or `null`/absent for an assembly (task 00066). */
  repairShipId?: number | null;
}

/**
 * A project as the shipyard shows it.
 */
export interface ShipyardDesign {
  designId: number;
  name: string;
  hullPartTypeId: number;
  hullNameKey: string;
  canEnqueue: boolean;
  reasonCode: string | null;
  requirementNameKey: string | null;
  requirementLevel: number | null;
  crew: number;
  credits: number;
  durationSeconds: number;
  costs: ShipyardCost[];
  parts: ShipyardPart[];
  /** The credits one finished ship of the project costs per hour. */
  upkeepPerHour?: number;
  /** The problems of the project that do not stop the assembly (task 00072). */
  warnings?: ShipDesignWarning[];
}

/**
 * A finished ship.
 */
export interface FinishedShip {
  id: number;
  planetId: number;
  designId: number;
  name: string;
  /** The localisation key of the name of the hull. */
  hullNameKey: string;
  /** The localisation key of the class of the hull: the group of the hull. */
  classNameKey: string;
  stateCode: string;
  crew: number;
  upkeepPerHour: number;
  modules: ShipyardPart[];
  /** The fleet the ship is in, or `null`/absent when it is free (task 00040). */
  fleetId?: number | null;
  /** The hull left after a battle, or `null`/absent for a whole hull (task 00066). */
  hullPoints?: number | null;
  /** The armor left after a battle, or `null`/absent for a whole armor (task 00066). */
  armorPoints?: number | null;
  /** Whether the hull, the armor or a part is damaged (task 00066). */
  damaged?: boolean;
  /** Whether the ship is in a repair record of the shipyard queue (task 00066). */
  underRepair?: boolean;
  /** What the repair takes, for a damaged ship that is not under repair (task 00066). */
  repairEstimate?: ShipRepairEstimate | null;
}

/**
 * What the repair of a damaged ship takes and whether it can be queued now (task 00066).
 */
export interface ShipRepairEstimate {
  costs: ShipyardCost[];
  /** The whole parts that replace the damaged ones, with how many the body has. */
  parts: ShipyardPart[];
  durationSeconds: number;
  canRepair: boolean;
  /** Why the repair cannot be queued, or `null`/absent when it can. */
  reasonCode?: string | null;
}

/**
 * A shipyard of a body with its queue, the projects and the finished ships.
 */
export interface ShipyardView {
  planetId: number;
  planetBuildingId: number | null;
  level: number;
  used: number;
  total: number;
  gameNow: string;
  timeMultiplier: number;
  orders: ShipyardOrder[];
  designs: ShipyardDesign[];
  ships: FinishedShip[];
}

const prefix = '/api/v1/fleet';

/**
 * The endpoints of the fleet module over HTTP.
 */
export function createFleetApi(http: HttpClient): FleetApi {
  return {
    async shipCatalog(planetId) {
      return camelize<ShipCatalog>(await http.get<unknown>(`${prefix}/ship-catalog?planet_id=${planetId}`));
    },
    async designs(planetId, includeArchived) {
      const query = new URLSearchParams();
      if (planetId !== undefined) {
        query.set('planet_id', String(planetId));
      }
      if (includeArchived) {
        query.set('include_archived', 'true');
      }
      const suffix = query.size > 0 ? `?${query.toString()}` : '';

      return camelize<ShipDesign[]>(await http.get<unknown>(`${prefix}/designs${suffix}`));
    },
    async design(designId) {
      return camelize<ShipDesign>(await http.get<unknown>(`${prefix}/designs/${designId}`));
    },
    async createDesign(request) {
      return camelize<ShipDesign>(
        await http.command<unknown>(`${prefix}/designs`, {
          planet_id: request.planetId,
          name: request.name,
          hull_part_type_id: request.hullPartTypeId,
          has_race_bonus_slot: request.hasRaceBonusSlot,
        }),
      );
    },
    async renameDesign(designId, name) {
      return camelize<ShipDesign>(await http.command<unknown>(`${prefix}/designs/rename`, { design_id: designId, name }));
    },
    async saveDesign(request) {
      return camelize<ShipDesign>(
        await http.command<unknown>(`${prefix}/designs/save`, {
          design_id: request.designId,
          hull_part_type_id: request.hullPartTypeId,
          has_race_bonus_slot: request.hasRaceBonusSlot,
          slots: request.slots.map((slot) => ({
            slot_index: slot.slotIndex,
            part_type_id: slot.partTypeId,
            mark_level: slot.markLevel,
            has_race_bonus: slot.hasRaceBonus,
            power_priority: slot.powerPriority ?? null,
          })),
        }),
      );
    },
    async archiveDesign(designId) {
      return camelize<ShipDesign>(await http.command<unknown>(`${prefix}/designs/archive`, { design_id: designId }));
    },
    async shipyard(planetId) {
      return camelize<ShipyardView>(await http.get<unknown>(`${prefix}/shipyards?planet_id=${planetId}`));
    },
    async enqueueShipyard(request) {
      return camelize<ShipyardView>(
        await http.command<unknown>(`${prefix}/shipyard/enqueue`, {
          planet_id: request.planetId,
          planet_building_id: request.planetBuildingId ?? null,
          design_id: request.designId,
          quantity: request.quantity,
        }),
      );
    },
    async cancelShipyard(orderId) {
      return camelize<ShipyardView>(await http.command<unknown>(`${prefix}/shipyard/cancel`, { order_id: orderId }));
    },
    async ships(planetId) {
      return camelize<FinishedShip[]>(await http.get<unknown>(`${prefix}/ships?planet_id=${planetId}`));
    },
    async disassembleShip(shipId) {
      return camelize<ShipyardView>(await http.command<unknown>(`${prefix}/ship/disassemble`, { ship_id: shipId }));
    },
    async repairShip(shipId, planetBuildingId) {
      return camelize<ShipyardView>(await http.command<unknown>(`${prefix}/ship/repair`, { ship_id: shipId, planet_building_id: planetBuildingId }));
    },
    async fleets() {
      return camelize<FleetsView>(await http.get<unknown>(`${prefix}/fleets`));
    },
    async fleetsInFlight() {
      return camelize<FleetsInFlight>(await http.get<unknown>(`${prefix}/fleets/in-flight`));
    },
    async createFleet(request) {
      return camelize<FleetsView>(
        await http.command<unknown>(`${prefix}/fleets`, { planet_id: request.planetId, name: request.name, ship_ids: request.shipIds }),
      );
    },
    async addFleetShips(request) {
      return camelize<FleetsView>(
        await http.command<unknown>(`${prefix}/fleets/add-ships`, { fleet_id: request.fleetId, ship_ids: request.shipIds }),
      );
    },
    async removeFleetShips(request) {
      return camelize<FleetsView>(
        await http.command<unknown>(`${prefix}/fleets/remove-ships`, { fleet_id: request.fleetId, ship_ids: request.shipIds }),
      );
    },
    async transferFleetShips(request) {
      return camelize<FleetsView>(
        await http.command<unknown>(`${prefix}/fleets/transfer-ships`, {
          fleet_id: request.fleetId,
          target_fleet_id: request.targetFleetId,
          ship_ids: request.shipIds,
        }),
      );
    },
    async renameFleet(request) {
      return camelize<FleetsView>(await http.command<unknown>(`${prefix}/fleets/rename`, { fleet_id: request.fleetId, name: request.name }));
    },
    async dissolveFleet(fleetId) {
      return camelize<FleetsView>(await http.command<unknown>(`${prefix}/fleets/dissolve`, { fleet_id: fleetId }));
    },
    async flightPlans() {
      return camelize<FlightPlan[]>(await http.get<unknown>(`${prefix}/flight-plans`));
    },
    async createFlightPlan(request) {
      return camelize<FlightPlan>(
        await http.command<unknown>(`${prefix}/flight-plans`, {
          fleet_id: request.fleetId,
          orders: request.orders.map((order) => toOrderPayload(order)),
          intercept: request.intercept === true,
        }),
      );
    },
    async saveFlightPlan(request) {
      return camelize<FlightPlan>(
        await http.command<unknown>(`${prefix}/flight-plans/save`, {
          fleet_id: request.fleetId,
          orders: request.orders.map((order) => toOrderPayload(order)),
          intercept: request.intercept === true,
        }),
      );
    },
    async deleteFlightPlan(fleetId) {
      await http.command<unknown>(`${prefix}/flight-plans/delete`, { fleet_id: fleetId });
    },
    async stopFlightPlan(fleetId) {
      return camelize<FlightPlan>(await http.command<unknown>(`${prefix}/flight-plans/stop`, { fleet_id: fleetId }));
    },
    async executeFlightPlan(fleetId) {
      return camelize<FlightPlan>(await http.command<unknown>(`${prefix}/flight-plans/execute`, { fleet_id: fleetId }));
    },
    async colonizeFlightPlan(request) {
      return camelize<FlightPlan>(
        await http.command<unknown>(`${prefix}/flight-plans/colonize`, { fleet_id: request.fleetId, planet_id: request.planetId }),
      );
    },
    async flightEstimate(request) {
      const query = new URLSearchParams({ fleet_id: String(request.fleetId), type_code: request.typeCode });

      writeTarget(query, 'target', request.target);
      writeTarget(query, 'from', request.from);

      try {
        return camelize<FlightEstimate>(await http.get<unknown>(`${prefix}/flight-plans/estimate?${query.toString()}`));
      } catch (error) {
        // The server answers «not found» for a place it does not know: there is nothing to count.
        if (error instanceof ApiError && error.status === notFoundStatus) {
          return null;
        }

        throw error;
      }
    },
    async draftEstimate(fleetId, orders) {
      const query = new URLSearchParams({
        fleet_id: String(fleetId),
        orders: JSON.stringify(orders.map((order) => toOrderPayload(order))),
      });

      return camelize<FlightPlanDraftEstimate>(await http.get<unknown>(`${prefix}/flight-plans/draft-estimate?${query.toString()}`));
    },
    async fleetHold(fleetId) {
      return camelize<FleetHold>(await http.get<unknown>(`${prefix}/fleets/${fleetId}/hold`));
    },
    async battleFormations(fleetId) {
      return camelize<BattleFormationsView>(await http.get<unknown>(`${prefix}/fleets/${fleetId}/formations`));
    },
    async saveBattleFormation(request) {
      return camelize<BattleFormationsView>(
        await http.command<unknown>(`${prefix}/battle-formations/save`, {
          fleet_id: request.fleetId,
          formation_id: request.formationId,
          expected_version: request.expectedVersion,
          name: request.name,
          squadrons: request.squadrons.map((squadron) => ({
            name: squadron.name,
            behavior_code: squadron.behaviorCode,
            target_rule_code: squadron.targetRuleCode,
            deploy_x: squadron.deployX,
            deploy_y: squadron.deployY,
            ship_ids: squadron.shipIds,
            hold_shares: squadron.holdShares.map((share) => ({
              kind: share.kind,
              part_type_id: share.partTypeId,
              share: share.share,
            })),
          })),
        }),
      );
    },
    async createBattleFormation(request) {
      return camelize<BattleFormationsView>(
        await http.command<unknown>(`${prefix}/battle-formations/create`, {
          fleet_id: request.fleetId,
          name: request.name,
          copy_from_formation_id: request.copyFromFormationId ?? null,
        }),
      );
    },
    async copyBattleFormation(request) {
      return camelize<BattleFormationsView>(
        await http.command<unknown>(`${prefix}/battle-formations/copy-from`, {
          fleet_id: request.fleetId,
          source_fleet_id: request.sourceFleetId,
          source_formation_id: request.sourceFormationId,
          name: request.name,
        }),
      );
    },
    async deleteBattleFormation(request) {
      return camelize<BattleFormationsView>(
        await http.command<unknown>(`${prefix}/battle-formations/delete`, {
          fleet_id: request.fleetId,
          formation_id: request.formationId,
        }),
      );
    },
    async setDefaultBattleFormation(request) {
      return camelize<BattleFormationsView>(
        await http.command<unknown>(`${prefix}/battle-formations/default`, {
          fleet_id: request.fleetId,
          formation_id: request.formationId,
        }),
      );
    },
    async cargoLoad(request) {
      return camelize<FleetHold>(
        await http.command<unknown>(`${prefix}/fleets/cargo-load`, {
          fleet_id: request.fleetId,
          items: request.items.map(cargoItemPayload),
        }),
      );
    },
    async cargoUnload(request) {
      return camelize<FleetHold>(
        await http.command<unknown>(`${prefix}/fleets/cargo-unload`, {
          fleet_id: request.fleetId,
          items: request.items.map(cargoItemPayload),
        }),
      );
    },
    async fuelEstimate(fleetId) {
      try {
        return camelize<FlightFuelEstimate>(
          await http.get<unknown>(`${prefix}/flight-plans/plan-estimate?fleet_id=${fleetId}`),
        );
      } catch (error) {
        // The server answers «not found» for a fleet or a plan it does not know: there is
        // nothing to count.
        if (error instanceof ApiError && error.status === notFoundStatus) {
          return null;
        }

        throw error;
      }
    },
  };
}

/**
 * Writes a place into the query of the estimate of a flight (task 00053).
 *
 * @param query The query.
 * @param prefix The prefix of the parameters of the place: `target` or `from`.
 * @param place The place, or nothing.
 */
function writeTarget(query: URLSearchParams, prefix: string, place: FlightEstimateTarget | undefined): void {
  if (place === undefined) {
    return;
  }

  query.set(`${prefix}_kind`, place.kind);
  query.set(`${prefix}_sector_id`, String(place.sectorId));
  query.set(`${prefix}_object_id`, String(place.objectId));

  if (place.systemId !== undefined) {
    query.set(`${prefix}_system_id`, String(place.systemId));
  }

  query.set(`${prefix}_x`, String(place.x));
  query.set(`${prefix}_y`, String(place.y));
  query.set(`${prefix}_z`, String(place.z));
}

/**
 * Turns an order of a flight plan into the fields the server reads (task 00050).
 *
 * @param order The order.
 * @returns The fields of the request.
 */
function toOrderPayload(order: FlightPlanOrderInput) {
  return {
    type_code: order.typeCode,
    target_kind: order.targetKind,
    target_sector_id: order.targetSectorId,
    target_system_id: order.targetSystemId,
    target_object_id: order.targetObjectId,
    target_x: order.targetX,
    target_y: order.targetY,
    target_z: order.targetZ,
    duration_seconds: order.durationSeconds,
    parameters: order.parameters,
  };
}
