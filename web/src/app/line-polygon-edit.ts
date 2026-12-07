import type { GeometryPoint } from './api-client';

function cross(a: GeometryPoint, b: GeometryPoint, p: GeometryPoint): number {
  return (b.x - a.x) * (p.y - a.y) - (b.y - a.y) * (p.x - a.x);
}

function onSegment(a: GeometryPoint, b: GeometryPoint, p: GeometryPoint): boolean {
  return p.x >= Math.min(a.x, b.x) && p.x <= Math.max(a.x, b.x)
    && p.y >= Math.min(a.y, b.y) && p.y <= Math.max(a.y, b.y);
}

function intersect(a: GeometryPoint, b: GeometryPoint, c: GeometryPoint, d: GeometryPoint): boolean {
  const abC = cross(a, b, c), abD = cross(a, b, d);
  const cdA = cross(c, d, a), cdB = cross(c, d, b);
  const opposite = (first: number, second: number) => first < 0 && second > 0 || first > 0 && second < 0;
  return opposite(abC, abD) && opposite(cdA, cdB)
    || abC === 0 && onSegment(a, b, c) || abD === 0 && onSegment(a, b, d)
    || cdA === 0 && onSegment(c, d, a) || cdB === 0 && onSegment(c, d, b);
}

export function validLinePolygonEdit(points: readonly GeometryPoint[], changedEdges: readonly number[]): boolean {
  if (points.length < 3) return false;
  const next = (index: number) => (index + 1) % points.length;
  const doubleArea = points.reduce((area, a, index) => {
    const b = points[next(index)];
    return area + a.x * b.y - a.y * b.x;
  }, 0);
  if (!Number.isFinite(doubleArea) || doubleArea === 0) return false;
  return changedEdges.every(index => {
    const a = points[index], b = points[next(index)];
    if (a.x === b.x && a.y === b.y) return false;
    return points.every((c, other) => {
      const d = points[next(other)];
      if (index === other) return true;
      // Adjacent edges may share only their common endpoint.
      if (next(index) === other) return cross(a, b, d) !== 0 || !onSegment(a, b, d) && !onSegment(c, d, a);
      if (next(other) === index) return cross(c, d, b) !== 0 || !onSegment(c, d, b) && !onSegment(a, b, c);
      return !intersect(a, b, c, d);
    });
  });
}
