using System.Linq.Expressions;

namespace PeopleBudget.Orchestrator.Domain.Specifications;

public interface ISpecification<T>
{
  Expression<Func<T, bool>> ToExpression();
  bool IsSatisfiedBy(T entity);
}

public abstract class Specification<T> : ISpecification<T>
{
  public abstract Expression<Func<T, bool>> ToExpression();

  public bool IsSatisfiedBy(T entity)
    => ToExpression().Compile().Invoke(entity);

  public Specification<T> And(Specification<T> other)
    => new AndSpecification<T>(this, other);

  public Specification<T> Or(Specification<T> other)
    => new OrSpecification<T>(this, other);

  public Specification<T> Not()
    => new NotSpecification<T>(this);
}

internal class AndSpecification<T> : Specification<T>
{
  private readonly Specification<T> _left;
  private readonly Specification<T> _right;

  public AndSpecification(Specification<T> left, Specification<T> right)
  {
    _left = left;
    _right = right;
  }

  public override Expression<Func<T, bool>> ToExpression()
  {
    var leftExpr = _left.ToExpression();
    var rightExpr = _right.ToExpression();
    var parameter = leftExpr.Parameters[0];
    var body = Expression.AndAlso(
      leftExpr.Body,
      new ParameterReplacer(rightExpr.Parameters[0], parameter).Visit(rightExpr.Body));
    return Expression.Lambda<Func<T, bool>>(body, parameter);
  }
}

internal class OrSpecification<T> : Specification<T>
{
  private readonly Specification<T> _left;
  private readonly Specification<T> _right;

  public OrSpecification(Specification<T> left, Specification<T> right)
  {
    _left = left;
    _right = right;
  }

  public override Expression<Func<T, bool>> ToExpression()
  {
    var leftExpr = _left.ToExpression();
    var rightExpr = _right.ToExpression();
    var parameter = leftExpr.Parameters[0];
    var body = Expression.OrElse(
      leftExpr.Body,
      new ParameterReplacer(rightExpr.Parameters[0], parameter).Visit(rightExpr.Body));
    return Expression.Lambda<Func<T, bool>>(body, parameter);
  }
}

internal class NotSpecification<T> : Specification<T>
{
  private readonly Specification<T> _spec;

  public NotSpecification(Specification<T> spec)
  {
    _spec = spec;
  }

  public override Expression<Func<T, bool>> ToExpression()
  {
    var expr = _spec.ToExpression();
    var body = Expression.Not(expr.Body);
    return Expression.Lambda<Func<T, bool>>(body, expr.Parameters[0]);
  }
}

internal class ParameterReplacer : ExpressionVisitor
{
  private readonly ParameterExpression _oldParameter;
  private readonly ParameterExpression _newParameter;

  public ParameterReplacer(ParameterExpression oldParameter, ParameterExpression newParameter)
  {
    _oldParameter = oldParameter;
    _newParameter = newParameter;
  }

  protected override Expression VisitParameter(ParameterExpression node)
    => node == _oldParameter ? _newParameter : base.VisitParameter(node);
}
