import { homography, ordered, Point, project, toPoints, toShares } from './photo-tools';

const square: Point[] = [
  [0, 0],
  [1, 0],
  [1, 1],
  [0, 1],
];

describe('homography', () => {
  it('maps each corner onto its target', () => {
    const quad: Point[] = [
      [10, 20],
      [300, 5],
      [320, 250],
      [0, 200],
    ];
    const h = homography(square, quad);
    square.forEach((p, i) => {
      const [u, v] = project(h, p[0], p[1]);
      expect(u).toBeCloseTo(quad[i][0], 6);
      expect(v).toBeCloseTo(quad[i][1], 6);
    });
  });

  it('is a plain scaling for a rectangle', () => {
    const h = homography(square, [
      [0, 0],
      [4, 0],
      [4, 2],
      [0, 2],
    ]);
    const [u, v] = project(h, 0.5, 0.5);
    expect(u).toBeCloseTo(2, 9);
    expect(v).toBeCloseTo(1, 9);
  });

  it('refuses corners that enclose no area', () => {
    const point: Point = [5, 5];
    expect(() => homography(square, [point, point, point, point])).toThrowError('The corners enclose no area.');
  });
});

describe('ordered', () => {
  it('puts the corners clockwise from the top left', () => {
    const shuffled: Point[] = [
      [0.9, 0.8],
      [0.1, 0.1],
      [0.2, 0.9],
      [0.8, 0.2],
    ];
    expect(ordered(shuffled)).toEqual([
      [0.1, 0.1],
      [0.8, 0.2],
      [0.9, 0.8],
      [0.2, 0.9],
    ]);
  });

  it('untangles a crossed-over shape', () => {
    // Top right and bottom right swapped while dragging.
    const crossed: Point[] = [
      [0, 0],
      [1, 1],
      [1, 0],
      [0, 1],
    ];
    expect(ordered(crossed)).toEqual(square);
  });
});

describe('shares', () => {
  it('turns eight numbers into points and back', () => {
    const corners = [0.1, 0.2, 0.9, 0.1, 0.8, 0.9, 0.2, 0.8];
    expect(toShares(toPoints(corners))).toEqual(corners);
  });
});
